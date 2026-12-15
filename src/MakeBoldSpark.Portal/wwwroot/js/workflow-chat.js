(() => {
    "use strict";
    const root = document.getElementById("workflow-chat");
    if (!root) return;

    const get = (id) => document.getElementById(id);
    const messages = get("wc-messages"), options = get("wc-options"), form = get("wc-form"), input = get("wc-input");
    const send = get("wc-send"), restart = get("wc-restart"), status = get("wc-status");
    const stepQuestion = get("wc-step-question"), stepEdit = get("wc-step-edit"), path = get("wc-path");
    const same = (a, b) => (a || "").toLowerCase() === (b || "").toLowerCase();

    let connection, conversationId, nodes = new Map(), current = null, reply = null, cardReceived = false, shownStep = null;

    function setStatus(text, state = "") { status.textContent = text; status.dataset.state = state; }
    function setBusy(busy) {
        for (const control of [input, send, restart, ...options.children]) control.disabled = busy;
        root.setAttribute("aria-busy", String(busy));
    }
    function element(tag, className, text) {
        const node = document.createElement(tag);
        if (className) node.className = className;
        if (text !== undefined) node.textContent = text;
        return node;
    }
    // Model text is untrusted: render bold and code as elements, everything else as text.
    function renderText(target, text) {
        target.replaceChildren(...text.split(/(\*\*[^*\n]+\*\*|`[^`\n]+`)/).filter(Boolean).map((part) =>
            /^\*\*[^*]+\*\*$/.test(part) ? element("strong", "", part.slice(2, -2))
                : /^`[^`]+`$/.test(part) ? element("code", "", part.slice(1, -1)) : document.createTextNode(part)));
    }
    function addMessage(kind, text) {
        const item = element("li", `wc-message wc-${kind}`);
        item.append(element("span", "wc-sender", kind === "user" ? "You" : kind === "note" ? "Workflow" : "PromptSpark"));
        const body = element("div", "wc-body");
        renderText(body, text);
        item.append(body);
        messages.append(item);
        messages.scrollTop = messages.scrollHeight;
        return body;
    }
    function showStep(node) {
        current = node;
        stepQuestion.textContent = node.question;
        const url = new URL(root.dataset.editUrl, location.origin);
        url.searchParams.set("id", node.id);
        stepEdit.href = url.pathname + url.search;
        stepEdit.hidden = false;
        path.append(element("li", "", node.question));
    }
    function finish() {
        options.replaceChildren();
        shownStep = null;
        addMessage("note", "That is the end of this conversation. Choose Start over to run it again.");
        stepQuestion.textContent = "This conversation is complete.";
        stepEdit.hidden = !current;
        setStatus("Complete", "connected");
        restart.disabled = false;
        restart.focus();
    }

    function onCard(json) {
        cardReceived = true;
        reply = null;
        const card = JSON.parse(json);
        const question = card.body?.find((part) => part.type === "TextBlock")?.text ?? "";
        const actions = card.body?.find((part) => part.type === "ActionSet")?.actions ?? [];
        // After a free-form question the server repeats the same step; only the choices need to return.
        if (shownStep !== current?.id) addMessage("bot", question);
        shownStep = current?.id ?? null;
        options.replaceChildren(...actions.map((action) => {
            const button = element("button", "btn btn-outline-primary", action.title);
            button.type = "button";
            button.addEventListener("click", () => answer(action.data?.option ?? action.title));
            return button;
        }));
    }
    function onMessage(_sender, text) {
        if (!text) return;
        reply ??= { body: addMessage("bot", ""), text: "" };
        reply.text += text;
        renderText(reply.body, reply.text);
        messages.scrollTop = messages.scrollHeight;
    }

    async function answer(text) {
        const response = text.trim();
        if (!response || input.disabled) return;
        addMessage("user", response);
        input.value = "";
        setBusy(true);
        setStatus("Thinking…");
        reply = null;
        cardReceived = false;
        const choice = current?.answers.find((item) => same(item.response, response));
        const next = choice && nodes.get(choice.nextNode);
        if (next) { showStep(next); shownStep = null; }
        try {
            // A choice without a following step ends the conversation.
            if (choice && !next) { finish(); return; }
            await connection.invoke("SendMessage", conversationId, response);
            if (!cardReceived && !reply) throw new Error("No reply received.");
            setStatus("Connected", "connected");
            setBusy(false);
            input.focus();
        } catch (error) {
            console.error("Workflow Chat message failed", error);
            fail("Something went wrong. Choose Start over to try again.");
        }
    }
    function fail(text) {
        options.replaceChildren();
        addMessage("note", text);
        setStatus("Not connected", "error");
        setBusy(true);
        restart.disabled = false;
    }

    async function start() {
        setBusy(true);
        setStatus("Connecting…");
        messages.replaceChildren(); options.replaceChildren(); path.replaceChildren();
        reply = null; shownStep = null; cardReceived = false; current = null;
        try {
            const response = await fetch(root.dataset.workflowUrl, { cache: "no-store" });
            if (!response.ok) throw new Error(`Workflow request failed (${response.status}).`);
            const workflow = await response.json();
            nodes = new Map(workflow.nodes.map((node) => [node.id, { ...node, answers: node.answers ?? [] }]));
            const first = nodes.get(workflow.startNode);
            if (!first) { fail("This workflow has no starting step. Open Edit to fix it."); return; }
            if (connection.state === signalR.HubConnectionState.Disconnected) await connection.start();
            conversationId = Array.from(crypto.getRandomValues(new Uint8Array(16)), (byte) => byte.toString(16).padStart(2, "0")).join("");
            showStep(first);
            await connection.invoke("SetUserName", conversationId, "You", root.dataset.fileName);
            await connection.invoke("SendMessage", conversationId, "");
            if (!cardReceived) throw new Error("The first step was not received.");
            setStatus("Connected", "connected");
            setBusy(false);
        } catch (error) {
            console.error("Workflow Chat could not start", error);
            fail("The conversation could not start. Choose Start over to try again.");
        }
    }

    connection = new signalR.HubConnectionBuilder().withUrl("/promptSparkHub").configureLogging(signalR.LogLevel.Warning).build();
    connection.on("ReceiveAdaptiveCard", onCard);
    connection.on("ReceiveMessage", onMessage);
    connection.onclose(() => fail("The connection was lost. Choose Start over to reconnect."));
    form.addEventListener("submit", (event) => { event.preventDefault(); answer(input.value); });
    restart.addEventListener("click", start);
    start();
})();
