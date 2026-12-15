export function baseWorkflow() {
    return {
        workflowName: "Workflow regression fixture",
        workflowId: "test-workflow",
        startNode: 1,
        nodes: [
            {
                id: 1,
                question: "Choose a tone.",
                answers: [
                    { response: "Friendly", system: "Be helpful.", nextNode: 2 },
                    { response: "Exit", nextNode: null }
                ]
            },
            {
                id: "2",
                question: "Choose expertise.",
                answers: [
                    { response: "Continue", nextNode: 3 },
                    { response: "Start over", nextNode: 1 }
                ]
            },
            {
                id: 3,
                question: "Ready to finish?",
                answers: [
                    { response: "Restart", nextNode: 1 },
                    { response: "Exit", nextNode: null }
                ]
            },
            {
                id: "detached",
                question: "Disconnected question.",
                answers: []
            }
        ]
    };
}