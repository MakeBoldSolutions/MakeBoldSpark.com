import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";
import vm from "node:vm";

const sourcePath = fileURLToPath(new URL(
    "../../../src/MakeBoldSpark.Portal/wwwroot/js/workflow-explorer.js",
    import.meta.url
));

const hookSource = `
    globalThis.__workflowExplorerTestHooks = Object.freeze({
        validateWorkflow,
        createGraph,
        edgePath
    });
`;

function createInertElement(id) {
    return {
        id,
        dataset: id === "workflow-explorer"
            ? { fileName: "workflow.json", workflowUrl: "/workflow.json" }
            : {},
        style: {},
        classList: { toggle() {} },
        value: "",
        hidden: false,
        disabled: false,
        textContent: "",
        addEventListener() {},
        setAttribute() {},
        removeAttribute() {},
        replaceChildren() {},
        appendChild() {},
        append() {},
        scrollTo() {}
    };
}

export function loadWorkflowFunctions(sourceOverride) {
    const source = sourceOverride === undefined
        ? readFileSync(sourcePath, "utf8")
        : sourceOverride;
    assert.equal(typeof source, "string", "Workflow script source must be a string.");

    const closureBoundary = /\n\}\)\(\);\s*$/;
    const boundaryMatches = source.match(new RegExp(closureBoundary.source, "g")) || [];
    assert.equal(boundaryMatches.length, 1, "Expected exactly one terminal outer-IIFE closure boundary.");

    let hookInsertionCount = 0;
    const instrumentedSource = source.replace(closureBoundary, (boundary) => {
        hookInsertionCount += 1;
        return `\n${hookSource}${boundary}`;
    });
    assert.equal(hookInsertionCount, 1, "Test hook must be inserted exactly once.");

    const elements = new Map();
    const document = {
        getElementById(id) {
            if (!elements.has(id)) elements.set(id, createInertElement(id));
            return elements.get(id);
        },
        createElement() {
            throw new Error("Unexpected DOM rendering while the test fetch is unresolved.");
        },
        createElementNS() {
            throw new Error("Unexpected SVG rendering while the test fetch is unresolved.");
        }
    };
    const fetchRequests = [];
    const context = vm.createContext({
        document,
        fetch(url, options) {
            fetchRequests.push({ url, options });
            return new Promise(() => {});
        }
    });

    new vm.Script(instrumentedSource, { filename: sourcePath }).runInContext(context);
    const hooks = context.__workflowExplorerTestHooks;
    assert.ok(hooks, "The instrumented workflow script did not expose its test hooks.");

    return {
        ...hooks,
        hookInsertionCount,
        fetchRequests
    };
}