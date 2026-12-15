import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";
import test from "node:test";
import { loadWorkflowFunctions } from "../helpers/workflow-script.mjs";
import { baseWorkflow } from "./fixtures.mjs";

const workflowJsonPath = fileURLToPath(new URL(
    "../../../src/MakeBoldSpark.Portal/wwwroot/workflows/chatassistant.json",
    import.meta.url
));

const workflowFunctions = loadWorkflowFunctions();

function validate(payload) {
    return workflowFunctions.validateWorkflow(payload);
}

function assertFiniteInBoundsPaths(graph, edgePath) {
    for (const edge of graph.edges) {
        const source = graph.positions.get(edge.sourceKey);
        const target = graph.positions.get(edge.targetKey);
        assert.ok(source, `Missing graph source position ${edge.sourceKey}`);
        assert.ok(target, `Missing graph target position ${edge.targetKey}`);

        for (const node of [source, target]) {
            assert.ok(Number.isFinite(node.x) && Number.isFinite(node.y));
            assert.ok(node.x >= 0 && node.y >= 0);
            assert.ok(node.x <= graph.width);
            assert.ok(node.y <= graph.height);
        }

        const path = edgePath(source, target, edge.index);
        const coordinates = path.match(/-?(?:\d+\.?\d*|\.\d+)(?:e[+-]?\d+)?/gi)?.map(Number) || [];
        assert.ok(coordinates.length > 0, `Edge ${edge.sourceKey} -> ${edge.targetKey} has no path coordinates.`);
        assert.ok(coordinates.every(Number.isFinite), `Edge ${edge.sourceKey} -> ${edge.targetKey} has non-finite coordinates.`);
        for (let index = 0; index < coordinates.length; index += 2) {
            assert.ok(coordinates[index] >= 0 && coordinates[index] <= graph.width,
                `Edge x-coordinate ${coordinates[index]} is outside graph width ${graph.width}.`);
            assert.ok(coordinates[index + 1] >= 0 && coordinates[index + 1] <= graph.height,
                `Edge y-coordinate ${coordinates[index + 1]} is outside graph height ${graph.height}.`);
        }
    }
}

test("loads the shipped script in an isolated VM and injects its test hook once", () => {
    assert.equal(workflowFunctions.hookInsertionCount, 1);
    assert.equal(typeof workflowFunctions.validateWorkflow, "function");
    assert.equal(typeof workflowFunctions.createGraph, "function");
    assert.equal(typeof workflowFunctions.edgePath, "function");
    assert.equal(workflowFunctions.fetchRequests.length, 1);
    assert.equal(workflowFunctions.fetchRequests[0].url, "/workflow.json");
});

test("normalizes mixed numeric and string IDs, including a numeric start node", () => {
    const workflow = validate(baseWorkflow());

    assert.deepEqual(Array.from(workflow.nodes, (node) => node.id), ["1", "2", "3", "detached"]);
    assert.equal(workflow.startNode, "1");
    assert.equal(workflow.startNodeDisplay, "1");
    assert.equal(workflow.startNodeWarning, "");
    assert.equal(workflow.nodes[0].answers[0].nextNode, 2);
    assert.equal(workflow.nodes[0].answers[0].hasNextNode, true);

    const graph = workflowFunctions.createGraph(workflow);
    assert.ok(graph.positions.has("node:1"));
    assert.ok(graph.positions.has("node:2"));
    assert.ok(graph.positions.has("node:3"));
    assert.ok(graph.positions.has("node:detached"));
    assert.equal(graph.edges.find((edge) => edge.sourceId === "1").targetKey, "node:2");
});

test("rejects invalid node IDs and duplicate IDs after normalization", () => {
    for (const id of [undefined, null, true, Infinity, "", "   ", "bad\u0000id"]) {
        const workflow = baseWorkflow();
        workflow.nodes[0].id = id;
        assert.throws(() => validate(workflow), /Node 1 ID/);
    }

    const duplicate = baseWorkflow();
    duplicate.nodes[1].id = " 1 ";
    assert.throws(() => validate(duplicate), /duplicate node ID "1" after normalization/);
});

test("accepts PascalCase workflow, node, and answer fields", () => {
    const workflow = validate({
        WorkflowName: "Pascal workflow",
        WorkflowId: "pascal-id",
        StartNode: 10,
        Nodes: [{
            Id: 10,
            Question: "Pascal question",
            Answers: [
                { Response: "Continue", System: "Pascal system", NextNode: 20 },
                { Response: "Finish", System: null, NextNode: null }
            ]
        }, {
            Id: "20",
            Question: "Next question",
            Answers: []
        }]
    });

    assert.equal(workflow.workflowName, "Pascal workflow");
    assert.equal(workflow.workflowId, "pascal-id");
    assert.equal(workflow.startNode, "10");
    assert.equal(workflow.nodes[0].answers[0].response, "Continue");
    assert.equal(workflow.nodes[0].answers[0].system, "Pascal system");
    assert.equal(workflow.nodes[0].answers[0].nextNode, 20);
    assert.equal(workflow.nodes[0].answers[1].system, "");
});

test("rejects malformed workflows, nodes, answers, and answer field types", async (t) => {
    const invalidPayloads = [
        ["non-object workflow", null],
        ["array workflow", []],
        ["missing nodes", { workflowName: "Missing" }],
        ["non-array nodes", { nodes: {} }],
        ["null node", { nodes: [null] }],
        ["array node", { nodes: [[]] }],
        ["missing question", { nodes: [{ id: 1, answers: [] }] }],
        ["non-string question", { nodes: [{ id: 1, question: 4 }] }],
        ["non-array answers", { nodes: [{ id: 1, question: "Question", answers: {} }] }],
        ["null answer", { nodes: [{ id: 1, question: "Question", answers: [null] }] }],
        ["array answer", { nodes: [{ id: 1, question: "Question", answers: [[]] }] }],
        ["missing response", { nodes: [{ id: 1, question: "Question", answers: [{}] }] }],
        ["non-string response", { nodes: [{ id: 1, question: "Question", answers: [{ response: 4 }] }] }],
        ["non-string system", {
            nodes: [{ id: 1, question: "Question", answers: [{ response: "Answer", system: 4 }] }]
        }]
    ];

    for (const [label, payload] of invalidPayloads) {
        await t.test(label, () => assert.throws(() => validate(payload), /invalid|JSON object/i));
    }
});

test("distinguishes null terminal answers from missing, blank, invalid, and unknown destinations", () => {
    const workflow = validate({
        nodes: [{
            id: "source",
            question: "Source",
            answers: [
                { response: "Terminal", nextNode: null },
                { response: "Missing" },
                { response: "Blank", nextNode: "" },
                { response: "Invalid", nextNode: false },
                { response: "Unknown", nextNode: "absent" }
            ]
        }]
    });
    const graph = workflowFunctions.createGraph(workflow);
    const byResponse = new Map(graph.edges.map((edge) => [edge.response, edge]));

    const terminal = graph.positions.get(byResponse.get("Terminal").targetKey);
    assert.equal(terminal.terminal, true);
    assert.equal(terminal.question, "Conversation ends");

    const missing = graph.positions.get(byResponse.get("Missing").targetKey);
    assert.equal(missing.terminal, true);
    assert.equal(missing.question, "Unresolved: nextNode is not defined");

    const blank = graph.positions.get(byResponse.get("Blank").targetKey);
    assert.equal(blank.terminal, true);
    assert.equal(blank.question, "Unresolved: nextNode is empty");

    const invalid = graph.positions.get(byResponse.get("Invalid").targetKey);
    assert.equal(invalid.terminal, true);
    assert.equal(invalid.question, "Unresolved: invalid nextNode reference");

    const unknown = graph.positions.get(byResponse.get("Unknown").targetKey);
    assert.equal(unknown.terminal, true);
    assert.equal(unknown.question, 'Unresolved: "absent"');
});

test("lays out cycles, self-loops, terminal edges, and disconnected nodes with finite paths", () => {
    const fixture = baseWorkflow();
    fixture.nodes[1].answers.push({ response: "Loop", nextNode: "2" });
    const workflow = validate(fixture);
    const graph = workflowFunctions.createGraph(workflow);

    assert.ok(graph.edges.some((edge) => edge.sourceId === "2" && edge.targetKey === "node:2"));
    assert.ok(graph.edges.some((edge) => edge.sourceId === "2" && edge.targetKey === "node:1"));
    assert.ok(graph.positions.has("node:detached"));
    assertFiniteInBoundsPaths(graph, workflowFunctions.edgePath);
});

test("preserves missing and invalid start-node warnings, including an empty workflow", () => {
    const unspecifiedStart = validate({ nodes: baseWorkflow().nodes });
    assert.equal(unspecifiedStart.startNode, "");
    assert.equal(unspecifiedStart.startNodeDisplay, "Not specified");
    assert.equal(unspecifiedStart.startNodeWarning, "");

    const missingStart = validate({ ...baseWorkflow(), startNode: "not-present" });
    assert.equal(missingStart.startNode, "not-present");
    assert.match(missingStart.startNodeWarning, /does not match any question/);

    const invalidStart = validate({ ...baseWorkflow(), startNode: {} });
    assert.equal(invalidStart.startNodeDisplay, "Invalid start node");
    assert.match(invalidStart.startNodeWarning, /configured start node is invalid/);

    const empty = validate({ workflowName: "Empty workflow", startNode: null, nodes: [] });
    assert.equal(empty.nodes.length, 0);
    assert.equal(empty.startNode, "");
    assert.equal(empty.startNodeDisplay, "Not specified");
    assert.equal(empty.startNodeWarning, "");
    assert.equal(workflowFunctions.createGraph(empty).edges.length, 0);
});

test("preserves literal potentially executable text in workflow data", () => {
    const dangerousText = '<img src=x onerror="alert(1)"><script>window.pwned=true</script>';
    const workflow = validate({
        workflowName: dangerousText,
        nodes: [{
            id: "literal",
            question: dangerousText,
            answers: [{ response: dangerousText, system: dangerousText, nextNode: null }]
        }]
    });

    assert.equal(workflow.workflowName, dangerousText);
    assert.equal(workflow.nodes[0].question, dangerousText);
    assert.equal(workflow.nodes[0].answers[0].response, dangerousText);
    assert.equal(workflow.nodes[0].answers[0].system, dangerousText);
});

test("validates the shipped chatassistant workflow and resolves its dynamic graph", () => {
    const payload = JSON.parse(readFileSync(workflowJsonPath, "utf8"));
    const workflow = validate(payload);
    const graph = workflowFunctions.createGraph(workflow);
    const questionCount = payload.nodes.length;
    const answerCount = payload.nodes.reduce((count, node) => count + (node.answers || []).length, 0);

    assert.equal(workflow.nodes.length, questionCount);
    assert.equal(graph.edges.length, answerCount);
    assert.equal(graph.edges.length, workflow.nodes.reduce((count, node) => count + node.answers.length, 0));
    for (const edge of graph.edges) {
        assert.ok(graph.positions.has(edge.sourceKey), `Missing source ${edge.sourceKey}`);
        assert.ok(graph.positions.has(edge.targetKey), `Missing target ${edge.targetKey}`);
    }
    assertFiniteInBoundsPaths(graph, workflowFunctions.edgePath);
});

test("source overrides prove the injected hooks execute the supplied shipped-script code", () => {
    const sourcePath = fileURLToPath(new URL(
        "../../../src/MakeBoldSpark.Portal/wwwroot/js/workflow-explorer.js",
        import.meta.url
    ));
    const originalSource = readFileSync(sourcePath, "utf8");
    const originalTerminalText = 'endpointText = "Conversation ends";';
    assert.equal(originalSource.split(originalTerminalText).length - 1, 1);

    const mutatedSource = originalSource.replace(originalTerminalText, 'endpointText = "Conversation terminates";');
    const mutatedFunctions = loadWorkflowFunctions(mutatedSource);
    const workflow = mutatedFunctions.validateWorkflow({
        nodes: [{ id: 1, question: "Question", answers: [{ response: "Done", nextNode: null }] }]
    });
    const graph = mutatedFunctions.createGraph(workflow);
    const terminal = graph.positions.get(graph.edges[0].targetKey);

    assert.equal(mutatedFunctions.hookInsertionCount, 1);
    assert.equal(terminal.question, "Conversation terminates");
});