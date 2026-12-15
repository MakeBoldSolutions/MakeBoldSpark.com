(() => {
    "use strict";

    const NODE_WIDTH = 206;
    const NODE_HEIGHT = 110;
    const COLUMN_GAP = 105;
    const ROW_GAP = 42;
    const PADDING = 66;
    const MIN_ZOOM = 0.08;
    const MAX_ZOOM = 1.5;
    const SVG_NS = "http://www.w3.org/2000/svg";

    const root = document.getElementById("workflow-explorer");
    if (!root) return;

    const elements = {
        fileName: root.dataset.fileName || "",
        workflowUrl: root.dataset.workflowUrl || "",
        refresh: document.getElementById("wf-refresh"),
        retry: document.getElementById("wf-retry"),
        state: document.getElementById("wf-state"),
        workflowName: document.getElementById("wf-workflow-name"),
        questionCount: document.getElementById("wf-question-count"),
        metadata: document.getElementById("wf-metadata"),
        workflowId: document.getElementById("wf-workflow-id"),
        startNode: document.getElementById("wf-start-node"),
        answerCount: document.getElementById("wf-answer-count"),
        sourceFile: document.getElementById("wf-source-file"),
        workspace: document.getElementById("wf-workspace"),
        viewport: document.getElementById("wf-viewport"),
        graphSpace: document.getElementById("wf-graph-space"),
        canvas: document.getElementById("wf-canvas"),
        indexCount: document.getElementById("wf-index-count"),
        search: document.getElementById("wf-search-steps"),
        nodeList: document.getElementById("wf-node-list"),
        inspector: document.getElementById("wf-inspector"),
        selectedLabel: document.getElementById("wf-selected-label"),
        selectedQuestion: document.getElementById("wf-selected-question"),
        answerHeading: document.getElementById("wf-answer-heading"),
        answerList: document.getElementById("wf-answer-list"),
        zoomOut: document.getElementById("wf-zoom-out"),
        zoomIn: document.getElementById("wf-zoom-in"),
        fit: document.getElementById("wf-fit"),
        resetZoom: document.getElementById("wf-reset-zoom")
    };

    const state = {
        workflow: null,
        graph: null,
        selectedId: "",
        zoom: 1,
        zoomFloor: MIN_ZOOM,
        loading: false
    };

    const own = (object, key) => Object.prototype.hasOwnProperty.call(object, key);

    function property(object, name) {
        if (own(object, name)) return { exists: true, value: object[name] };
        const pascalName = name.charAt(0).toUpperCase() + name.slice(1);
        if (own(object, pascalName)) return { exists: true, value: object[pascalName] };
        return { exists: false, value: undefined };
    }

    function normalizeId(value, description) {
        if (typeof value !== "string" && !(typeof value === "number" && Number.isFinite(value))) {
            throw new Error(`${description} must be a string or finite number.`);
        }
        const id = String(value).trim();
        if (!id) throw new Error(`${description} cannot be empty.`);
        if (id.length > 256) throw new Error(`${description} is longer than 256 characters.`);
        if (/[\u0000-\u001f\u007f]/.test(id)) throw new Error(`${description} contains control characters.`);
        return id;
    }

    function validateWorkflow(payload) {
        if (!payload || typeof payload !== "object" || Array.isArray(payload)) {
            throw new Error("The workflow endpoint did not return a JSON object.");
        }

        const nodesField = property(payload, "nodes");
        if (!nodesField.exists || !Array.isArray(nodesField.value)) {
            throw new Error("The workflow data is invalid: nodes must be an array.");
        }

        const workflowNameField = property(payload, "workflowName");
        const workflowIdField = property(payload, "workflowId");
        const startNodeField = property(payload, "startNode");
        const nodes = [];
        const nodeIds = new Set();

        nodesField.value.forEach((rawNode, nodeIndex) => {
            const label = `Node ${nodeIndex + 1}`;
            if (!rawNode || typeof rawNode !== "object" || Array.isArray(rawNode)) {
                throw new Error(`The workflow data is invalid: ${label} must be an object.`);
            }

            const idField = property(rawNode, "id");
            let id;
            try {
                id = normalizeId(idField.value, `${label} ID`);
            } catch (error) {
                throw new Error(`The workflow data is invalid: ${error.message}`);
            }
            if (nodeIds.has(id)) {
                throw new Error(`The workflow data is invalid: duplicate node ID "${id}" after normalization.`);
            }
            nodeIds.add(id);

            const questionField = property(rawNode, "question");
            if (!questionField.exists || typeof questionField.value !== "string") {
                throw new Error(`The workflow data is invalid: question for node "${id}" must be a string.`);
            }

            const answersField = property(rawNode, "answers");
            if (answersField.exists && answersField.value !== null && !Array.isArray(answersField.value)) {
                throw new Error(`The workflow data is invalid: answers for node "${id}" must be an array.`);
            }

            const answers = (answersField.value || []).map((rawAnswer, answerIndex) => {
                if (!rawAnswer || typeof rawAnswer !== "object" || Array.isArray(rawAnswer)) {
                    throw new Error(`The workflow data is invalid: answer ${answerIndex + 1} for node "${id}" must be an object.`);
                }
                const responseField = property(rawAnswer, "response");
                if (!responseField.exists || typeof responseField.value !== "string") {
                    throw new Error(`The workflow data is invalid: response ${answerIndex + 1} for node "${id}" must be a string.`);
                }
                const systemField = property(rawAnswer, "system");
                if (systemField.exists && systemField.value !== null && typeof systemField.value !== "string") {
                    throw new Error(`The workflow data is invalid: system text for answer ${answerIndex + 1} of node "${id}" must be a string.`);
                }
                const nextNodeField = property(rawAnswer, "nextNode");
                return {
                    response: responseField.value,
                    system: typeof systemField.value === "string" ? systemField.value : "",
                    hasNextNode: nextNodeField.exists,
                    nextNode: nextNodeField.value
                };
            });

            nodes.push({ id, question: questionField.value, answers });
        });

        const workflowName = workflowNameField.exists && typeof workflowNameField.value === "string"
            ? workflowNameField.value
            : elements.fileName;
        const workflowId = workflowIdField.exists && typeof workflowIdField.value === "string"
            ? workflowIdField.value
            : "";

        let startNode = "";
        let startNodeDisplay = "Not specified";
        let startNodeWarning = "";
        if (startNodeField.exists && startNodeField.value !== null) {
            try {
                startNode = normalizeId(startNodeField.value, "Start node ID");
                startNodeDisplay = startNode;
                if (!nodeIds.has(startNode)) {
                    startNodeWarning = `The configured start node "${startNode}" does not match any question. All questions are still shown.`;
                }
            } catch (error) {
                startNodeDisplay = "Invalid start node";
                startNodeWarning = `The configured start node is invalid: ${error.message} All questions are still shown.`;
            }
        }

        return {
            workflowName: workflowName || elements.fileName || "Unnamed workflow",
            workflowId,
            startNode,
            startNodeDisplay,
            startNodeWarning,
            nodes
        };
    }

    function makeTerminalKey(kind, value) {
        return `${kind}:${value}`;
    }

    function createGraph(workflow) {
        const nodeById = new Map(workflow.nodes.map((node) => [node.id, node]));
        const graphNodes = workflow.nodes.map((node) => ({
            key: `node:${node.id}`,
            id: node.id,
            question: node.question,
            answers: node.answers,
            terminal: false
        }));
        const terminals = new Map();
        const edges = [];

        function terminalFor(key, question) {
            if (!terminals.has(key)) {
                const terminal = {
                    key: `terminal:${terminals.size}`,
                    id: "",
                    question,
                    answers: [],
                    terminal: true
                };
                terminals.set(key, terminal);
                graphNodes.push(terminal);
            }
            return terminals.get(key);
        }

        workflow.nodes.forEach((node) => {
            node.answers.forEach((answer, index) => {
                let targetKey;
                let targetNode = null;
                let endpointText = "";

                if (answer.hasNextNode && answer.nextNode === null) {
                    endpointText = "Conversation ends";
                    targetNode = terminalFor(makeTerminalKey("end", ""), endpointText);
                    targetKey = targetNode.key;
                } else if (!answer.hasNextNode) {
                    endpointText = "Unresolved: nextNode is not defined";
                    targetNode = terminalFor(makeTerminalKey("missing", ""), endpointText);
                    targetKey = targetNode.key;
                } else {
                    let destinationId;
                    try {
                        destinationId = normalizeId(answer.nextNode, "Answer destination ID");
                    } catch {
                        endpointText = answer.nextNode === "" ? "Unresolved: nextNode is empty" : "Unresolved: invalid nextNode reference";
                        targetNode = terminalFor(makeTerminalKey("invalid", endpointText), endpointText);
                        targetKey = targetNode.key;
                    }
                    if (!targetNode) {
                        const destination = nodeById.get(destinationId);
                        if (destination) {
                            targetKey = `node:${destination.id}`;
                        } else {
                            endpointText = `Unresolved: "${destinationId}"`;
                            targetNode = terminalFor(makeTerminalKey("reference", destinationId), endpointText);
                            targetKey = targetNode.key;
                        }
                    }
                }

                edges.push({
                    sourceId: node.id,
                    sourceKey: `node:${node.id}`,
                    targetKey,
                    response: answer.response,
                    system: answer.system,
                    index,
                    endpointText,
                    element: null
                });
            });
        });

        const outgoing = new Map(graphNodes.map((node) => [node.key, []]));
        edges.forEach((edge) => {
            if (!outgoing.has(edge.sourceKey)) outgoing.set(edge.sourceKey, []);
            outgoing.get(edge.sourceKey).push(edge.targetKey);
        });

        const levels = new Map();
        function traverse(startKey, initialLevel) {
            const queue = [startKey];
            levels.set(startKey, initialLevel);
            for (let i = 0; i < queue.length; i += 1) {
                const current = queue[i];
                const nextLevel = (levels.get(current) || 0) + 1;
                (outgoing.get(current) || []).forEach((targetKey) => {
                    if (!levels.has(targetKey)) {
                        levels.set(targetKey, nextLevel);
                        queue.push(targetKey);
                    }
                });
            }
        }

        const start = nodeById.get(workflow.startNode);
        if (start) traverse(`node:${start.id}`, 0);
        graphNodes.forEach((node) => {
            if (!levels.has(node.key)) {
                const nextLevel = levels.size ? Math.max(...levels.values()) + 1 : 0;
                traverse(node.key, nextLevel);
            }
        });

        const columns = new Map();
        graphNodes.forEach((node) => {
            const level = levels.get(node.key) || 0;
            if (!columns.has(level)) columns.set(level, []);
            columns.get(level).push(node);
        });

        const positions = new Map();
        let maxRows = 1;
        columns.forEach((column, level) => {
            maxRows = Math.max(maxRows, column.length);
            column.forEach((node, row) => {
                positions.set(node.key, {
                    ...node,
                    x: PADDING + level * (NODE_WIDTH + COLUMN_GAP),
                    y: PADDING + row * (NODE_HEIGHT + ROW_GAP)
                });
            });
        });

        const maxLevel = Math.max(0, ...columns.keys());
        const width = PADDING * 2 + (maxLevel + 1) * NODE_WIDTH + maxLevel * COLUMN_GAP;
        const height = PADDING * 2 + maxRows * NODE_HEIGHT + (maxRows - 1) * ROW_GAP;
        return { positions, edges, width, height };
    }

    function element(tagName, className, text) {
        const node = document.createElement(tagName);
        if (className) node.className = className;
        if (text !== undefined) node.textContent = text;
        return node;
    }

    function svgElement(tagName, attributes) {
        const node = document.createElementNS(SVG_NS, tagName);
        Object.entries(attributes || {}).forEach(([name, value]) => node.setAttribute(name, String(value)));
        return node;
    }

    function edgePath(source, target, edgeIndex) {
        const sourceX = source.x + NODE_WIDTH;
        const sourceY = source.y + NODE_HEIGHT / 2 + ((edgeIndex % 3) - 1) * 12;
        const targetX = target.x;
        const targetY = target.y + NODE_HEIGHT / 2;

        if (source.key === target.key || targetX < sourceX + 15) {
            const lift = Math.max(15, Math.min(source.y, target.y) - 34 - (edgeIndex % 3) * 8);
            return `M ${sourceX} ${sourceY} C ${sourceX + 42} ${sourceY}, ${sourceX + 55} ${lift}, ${source.x + NODE_WIDTH / 2} ${lift} S ${targetX - 48} ${targetY}, ${targetX} ${targetY}`;
        }

        const bend = Math.max(45, (targetX - sourceX) * .46);
        return `M ${sourceX} ${sourceY} C ${sourceX + bend} ${sourceY}, ${targetX - bend} ${targetY}, ${targetX} ${targetY}`;
    }

    function renderMap() {
        const graph = state.graph;
        elements.canvas.replaceChildren();
        elements.canvas.style.width = `${graph.width}px`;
        elements.canvas.style.height = `${graph.height}px`;

        const svg = svgElement("svg", {
            class: "wf-edge-svg",
            width: graph.width,
            height: graph.height,
            viewBox: `0 0 ${graph.width} ${graph.height}`,
            "aria-hidden": "true",
            focusable: "false"
        });
        const defs = svgElement("defs");
        const normalMarker = svgElement("marker", {
            id: "wf-arrow",
            markerWidth: 7,
            markerHeight: 7,
            refX: 6,
            refY: 3.5,
            orient: "auto",
            markerUnits: "strokeWidth"
        });
        const activeMarker = svgElement("marker", {
            id: "wf-arrow-active",
            markerWidth: 7,
            markerHeight: 7,
            refX: 6,
            refY: 3.5,
            orient: "auto",
            markerUnits: "strokeWidth"
        });
        normalMarker.appendChild(svgElement("path", { d: "M 0 0 L 7 3.5 L 0 7 z", fill: "var(--wf-line)" }));
        activeMarker.appendChild(svgElement("path", { d: "M 0 0 L 7 3.5 L 0 7 z", fill: "var(--wf-rust)" }));
        defs.append(normalMarker, activeMarker);
        svg.appendChild(defs);

        graph.edges.forEach((edge) => {
            const source = graph.positions.get(edge.sourceKey);
            const target = graph.positions.get(edge.targetKey);
            const path = svgElement("path", {
                d: edgePath(source, target, edge.index),
                class: "wf-edge",
                "marker-end": "url(#wf-arrow)"
            });
            const title = svgElement("title");
            title.textContent = `${edge.sourceId}: ${edge.response} → ${target.terminal ? target.question : target.id}`;
            path.appendChild(title);
            edge.element = path;
            svg.appendChild(path);
        });
        elements.canvas.appendChild(svg);

        graph.positions.forEach((node) => {
            if (node.terminal) {
                const card = element("div", "wf-node wf-node-terminal");
                card.style.left = `${node.x}px`;
                card.style.top = `${node.y}px`;
                card.append(
                    element("span", "wf-node-label", "Workflow endpoint"),
                    element("span", "wf-node-question", node.question),
                    element("span", "wf-node-out", "No question defined for this endpoint")
                );
                elements.canvas.appendChild(card);
                return;
            }

            const button = element("button", "wf-node");
            button.type = "button";
            button.style.left = `${node.x}px`;
            button.style.top = `${node.y}px`;
            button.setAttribute("aria-pressed", "false");
            button.append(
                element("span", "wf-node-label", `${node.id === state.workflow.startNode ? "Start" : "Step"} / ${node.id}`),
                element("span", "wf-node-question", node.question),
                element("span", "wf-node-out", `${node.answers.length} ${node.answers.length === 1 ? "choice" : "choices"}`)
            );
            button.addEventListener("click", () => selectNode(node.id, false));
            node.button = button;
            elements.canvas.appendChild(button);
        });

        applyZoom();
        updateSelection();
    }

    function applyZoom() {
        if (!state.graph) return;
        elements.graphSpace.style.width = `${state.graph.width * state.zoom}px`;
        elements.graphSpace.style.height = `${state.graph.height * state.zoom}px`;
        elements.canvas.style.transform = `scale(${state.zoom})`;
        elements.zoomOut.disabled = state.zoom <= state.zoomFloor;
        elements.zoomIn.disabled = state.zoom >= MAX_ZOOM;
    }

    function renderIndex() {
        const query = elements.search.value.trim().toLocaleLowerCase();
        const visibleNodes = state.workflow.nodes.filter((node) =>
            `${node.id} ${node.question}`.toLocaleLowerCase().includes(query)
        );
        elements.nodeList.replaceChildren();

        if (!visibleNodes.length) {
            elements.nodeList.appendChild(element("p", "wf-list-empty", "No steps match that search."));
            return;
        }

        visibleNodes.forEach((node) => {
            const button = element("button");
            button.type = "button";
            const id = element("b", "", node.id);
            const question = element("span", "", node.question);
            button.append(id, question);
            button.addEventListener("click", () => selectNode(node.id, true));
            node.indexButton = button;
            elements.nodeList.appendChild(button);
        });
    }

    function renderInspector() {
        const node = state.workflow.nodes.find((item) => item.id === state.selectedId);
        if (!node) {
            elements.inspector.hidden = true;
            return;
        }

        elements.inspector.hidden = false;
        elements.selectedLabel.textContent = `Selected step / ${node.id}${node.id === state.workflow.startNode ? " / Start" : ""}`;
        elements.selectedQuestion.textContent = node.question;
        elements.answerHeading.textContent = `${node.answers.length} ${node.answers.length === 1 ? "answer" : "answers"} / destinations`;
        elements.answerList.replaceChildren();

        if (!node.answers.length) {
            elements.answerList.appendChild(element("p", "wf-no-answers", "This step has no answers defined in the source workflow."));
            return;
        }

        node.answers.forEach((answer, index) => {
            const targetId = answer.hasNextNode && answer.nextNode !== null
                ? safelyNormalizeDestination(answer.nextNode)
                : null;
            const target = targetId === null
                ? null
                : state.workflow.nodes.find((item) => item.id === targetId) || null;
            let destinationText;
            let destinationLabel;

            if (answer.hasNextNode && answer.nextNode === null) {
                destinationText = "Conversation ends.";
                destinationLabel = "Conversation ends";
            } else if (!answer.hasNextNode) {
                destinationText = "Unresolved: nextNode is not defined in the workflow data.";
                destinationLabel = "Unresolved";
            } else if (target) {
                destinationText = `Leads to: ${target.question}`;
                destinationLabel = `↳ ${target.id}`;
            } else if (targetId === null) {
                destinationText = answer.nextNode === ""
                    ? "Unresolved: nextNode is empty."
                    : "Unresolved: nextNode is not a valid ID.";
                destinationLabel = "Unresolved";
            } else {
                destinationText = `Unresolved: target "${targetId}" is not defined in this workflow.`;
                destinationLabel = "Unresolved";
            }

            const button = element("button", "wf-answer");
            button.type = "button";
            button.disabled = !target;
            button.appendChild(element("span", "wf-answer-index", String(index + 1).padStart(2, "0")));

            const copy = element("span", "wf-answer-copy");
            copy.appendChild(element("strong", "", answer.response || "(No response text provided)"));
            if (answer.system) copy.appendChild(element("small", "", `System: ${answer.system}`));
            copy.appendChild(element("small", "", destinationText));
            button.append(copy, element("span", "wf-answer-target", destinationLabel));

            if (target) button.addEventListener("click", () => selectNode(target.id, true));
            elements.answerList.appendChild(button);
        });
    }

    function safelyNormalizeDestination(value) {
        try {
            return normalizeId(value, "Answer destination ID");
        } catch {
            return null;
        }
    }

    function updateSelection() {
        if (!state.graph) return;
        state.graph.positions.forEach((node) => {
            if (node.terminal || !node.button) return;
            const selected = node.id === state.selectedId;
            node.button.classList.toggle("is-selected", selected);
            node.button.classList.toggle("is-start", node.id === state.workflow.startNode);
            node.button.setAttribute("aria-pressed", String(selected));
        });
        state.workflow.nodes.forEach((node) => {
            if (!node.indexButton) return;
            const selected = node.id === state.selectedId;
            node.indexButton.classList.toggle("is-selected", selected);
            if (selected) node.indexButton.setAttribute("aria-current", "step");
            else node.indexButton.removeAttribute("aria-current");
        });
        state.graph.edges.forEach((edge) => {
            const active = edge.sourceId === state.selectedId;
            edge.element.classList.toggle("is-related", active);
            edge.element.setAttribute("marker-end", active ? "url(#wf-arrow-active)" : "url(#wf-arrow)");
        });
    }

    function selectNode(id, scrollToNode) {
        if (!state.workflow.nodes.some((node) => node.id === id)) return;
        state.selectedId = id;
        updateSelection();
        renderInspector();
        if (!scrollToNode) return;

        const position = state.graph.positions.get(`node:${id}`);
        if (!position) return;
        elements.viewport.scrollTo({
            left: Math.max(0, (position.x + NODE_WIDTH / 2) * state.zoom - elements.viewport.clientWidth / 2),
            top: Math.max(0, (position.y + NODE_HEIGHT / 2) * state.zoom - elements.viewport.clientHeight / 2),
            behavior: "smooth"
        });
    }

    function renderWorkflow(workflow) {
        state.workflow = workflow;
        state.graph = createGraph(workflow);
        state.zoom = 1;
        state.zoomFloor = MIN_ZOOM;
        state.selectedId = workflow.nodes.some((node) => node.id === workflow.startNode)
            ? workflow.startNode
            : (workflow.nodes[0] ? workflow.nodes[0].id : "");

        elements.workflowName.textContent = workflow.workflowName;
        elements.questionCount.textContent = String(workflow.nodes.length).padStart(2, "0");
        elements.workflowId.textContent = workflow.workflowId || "Not specified";
        elements.startNode.textContent = workflow.startNodeDisplay;
        elements.answerCount.textContent = String(workflow.nodes.reduce((count, node) => count + node.answers.length, 0));
        elements.sourceFile.textContent = elements.fileName;
        elements.metadata.hidden = false;
        elements.indexCount.textContent = `Index / ${workflow.nodes.length} ${workflow.nodes.length === 1 ? "step" : "steps"}`;

        if (!workflow.nodes.length) {
            elements.workspace.hidden = true;
            elements.inspector.hidden = true;
            showState("This workflow contains no question steps.", "is-empty");
            return;
        }

        elements.workspace.hidden = false;
        renderMap();
        renderIndex();
        renderInspector();

        if (workflow.startNodeWarning) showState(workflow.startNodeWarning, "is-warning");
        else hideState();
    }

    function showState(message, className, isError) {
        elements.state.hidden = false;
        elements.state.className = `wf-state${className ? ` ${className}` : ""}`;
        elements.state.textContent = message;
        elements.state.setAttribute("role", isError ? "alert" : "status");
    }

    function hideState() {
        elements.state.hidden = true;
        elements.state.textContent = "";
    }

    async function loadWorkflow() {
        if (state.loading) return;
        state.loading = true;
        root.setAttribute("aria-busy", "true");
        elements.refresh.disabled = true;
        elements.retry.hidden = true;
        elements.workspace.hidden = true;
        elements.inspector.hidden = true;
        elements.metadata.hidden = true;
        showState("Loading workflow data…", "");

        try {
            if (!elements.workflowUrl) throw new Error("The workflow data URL was not generated for this page.");
            const response = await fetch(elements.workflowUrl, {
                method: "GET",
                headers: { Accept: "application/json" },
                credentials: "same-origin",
                cache: "no-store"
            });
            if (!response.ok) {
                throw new Error(`The workflow endpoint returned HTTP ${response.status} ${response.statusText || ""}.`.trim());
            }

            let payload;
            try {
                payload = await response.json();
            } catch {
                throw new Error("The workflow endpoint did not return valid JSON.");
            }

            const workflow = validateWorkflow(payload);
            renderWorkflow(workflow);
        } catch (error) {
            const message = error instanceof Error ? error.message : "An unexpected error occurred.";
            showState(`Unable to load this workflow. ${message}`, "is-error", true);
            elements.retry.hidden = false;
        } finally {
            state.loading = false;
            root.removeAttribute("aria-busy");
            elements.refresh.disabled = false;
        }
    }

    elements.refresh.addEventListener("click", loadWorkflow);
    elements.retry.addEventListener("click", loadWorkflow);
    elements.search.addEventListener("input", renderIndex);
    elements.zoomOut.addEventListener("click", () => {
        state.zoom = Math.max(state.zoomFloor, Math.round((state.zoom - .15) * 100) / 100);
        applyZoom();
    });
    elements.zoomIn.addEventListener("click", () => {
        state.zoom = Math.min(MAX_ZOOM, Math.round((state.zoom + .15) * 100) / 100);
        applyZoom();
    });
    elements.fit.addEventListener("click", () => {
        if (!state.graph) return;
        const availableWidth = elements.viewport.clientWidth;
        const fitZoom = Math.min(1, Math.max(Number.EPSILON, (availableWidth - 30) / state.graph.width));
        state.zoomFloor = Math.min(MIN_ZOOM, fitZoom);
        state.zoom = fitZoom;
        applyZoom();
        elements.viewport.scrollTo({ left: 0, top: 0, behavior: "smooth" });
    });
    elements.resetZoom.addEventListener("click", () => {
        state.zoomFloor = MIN_ZOOM;
        state.zoom = 1;
        applyZoom();
        elements.viewport.scrollTo({ left: 0, top: 0, behavior: "smooth" });
    });

    document.getElementById("wf-filename").textContent = elements.fileName;
    loadWorkflow();
})();