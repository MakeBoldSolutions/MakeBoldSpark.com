import { test as base, expect } from '@playwright/test';
import { readFileSync } from 'node:fs';
import { baseWorkflow } from './tests/fixtures.mjs';

const actualWorkflow = JSON.parse(readFileSync(
  new URL('../../src/MakeBoldSpark.Portal/wwwroot/workflows/chatassistant.json', import.meta.url), 'utf8'
));
const route = '/PromptSpark/Workflow/Flowchart?fileName=chatassistant.json';
const dataPattern = '**/PromptSpark/Workflow/GetWorkflowData?**';

const test = base.extend({
  javascriptErrors: [async ({ page }, use) => {
    const errors = [];
    page.on('pageerror', error => errors.push(error.message));
    await use(errors);
    expect(errors, 'No uncaught JavaScript errors').toEqual([]);
  }, { auto: true }]
});

async function openFixture(page, payload = baseWorkflow()) {
  const requests = [];
  await page.route(dataPattern, async request => {
    requests.push(request.request().url());
    await request.fulfill({ json: payload });
  });
  await page.goto(route);
  await expect(page.locator('#wf-workspace')).toBeVisible();
  return requests;
}

test('compiled Razor loads real versioned assets and the source workflow at the existing route', async ({ page }) => {
  const assets = [];
  page.on('response', response => {
    if (/\/(css|js)\/workflow-explorer\./.test(response.url())) assets.push(response);
  });
  await page.goto(route);
  await expect(page.locator('#wf-workspace')).toBeVisible();
  await expect(page.locator('#wf-workflow-name')).toHaveText(actualWorkflow.workflowName);
  await expect(page.locator('#wf-question-count')).toHaveText(String(actualWorkflow.nodes.length).padStart(2, '0'));
  await expect(page.locator('#wf-node-list > button')).toHaveCount(actualWorkflow.nodes.length);
  await expect(page.locator('#wf-answer-count')).toHaveText(
    String(actualWorkflow.nodes.reduce((sum, node) => sum + (node.answers || []).length, 0))
  );
  expect(assets).toHaveLength(2);
  for (const asset of assets) {
    expect(asset.status()).toBe(200);
    expect(new URL(asset.url()).searchParams.get('v')).toBeTruthy();
  }
  const endpoint = await page.locator('#workflow-explorer').getAttribute('data-workflow-url');
  expect(new URL(endpoint, page.url()).pathname).toBe('/PromptSpark/Workflow/GetWorkflowData');
  expect(new URL(endpoint, page.url()).searchParams.get('fileName')).toBe('chatassistant.json');
  await expect(page.locator('.wf-back')).toHaveAttribute('href', '/PromptSpark/Workflow');
  await page.locator('.wf-back').click();
  await expect(page).toHaveURL(/\/PromptSpark\/Workflow$/);
  await expect(page.locator('body')).toHaveText('Workflow list test fixture');
});

test('map, index and answer links select the right step; search can be cleared', async ({ page }) => {
  await openFixture(page);
  await expect(page.locator('#wf-selected-question')).toHaveText('Choose a tone.');
  await page.locator('#wf-answer-list .wf-answer').filter({ hasText: 'Friendly' }).click();
  await expect(page.locator('#wf-selected-question')).toHaveText('Choose expertise.');
  await expect(page.locator('#wf-canvas button[aria-pressed="true"]')).toContainText('Step / 2');
  await expect(page.locator('#wf-node-list button[aria-current="step"]')).toContainText('Choose expertise.');
  await page.locator('#wf-search-steps').fill('expertise');
  await expect(page.locator('#wf-node-list > button')).toHaveCount(1);
  await page.locator('#wf-search-steps').fill('no matching question');
  await expect(page.locator('#wf-node-list')).toHaveText('No steps match that search.');
  await page.locator('#wf-search-steps').fill('');
  await expect(page.locator('#wf-node-list > button')).toHaveCount(4);
  await page.locator('#wf-canvas button').filter({ hasText: 'Step / 3' }).click();
  await expect(page.locator('#wf-selected-question')).toHaveText('Ready to finish?');
  await expect(page.locator('#wf-answer-list .wf-answer').filter({ hasText: 'Exit' })).toBeDisabled();
  await expect(page.locator('#wf-answer-list')).toContainText('Conversation ends.');
  await page.locator('#wf-answer-list .wf-answer').filter({ hasText: 'Restart' }).click();
  await expect(page.locator('#wf-selected-question')).toHaveText('Choose a tone.');
  await page.locator('#wf-node-list > button').filter({ hasText: 'Disconnected question.' }).click();
  await expect(page.locator('#wf-selected-question')).toHaveText('Disconnected question.');
  await expect(page.locator('#wf-answer-list')).toContainText('This step has no answers defined');
});

test('terminal, missing, blank, malformed and dangling destinations remain inspectable', async ({ page }) => {
  const payload = baseWorkflow();
  payload.nodes[0].answers = [
    { response: 'Terminal', nextNode: null },
    { response: 'Missing' },
    { response: 'Blank', nextNode: '' },
    { response: 'Malformed', nextNode: false },
    { response: 'Dangling', nextNode: 'unknown-node' }
  ];
  await openFixture(page, payload);
  await expect(page.locator('#wf-answer-list .wf-answer')).toHaveCount(5);
  await expect(page.locator('#wf-answer-list .wf-answer:disabled')).toHaveCount(5);
  await expect(page.locator('#wf-answer-list')).toContainText('Conversation ends.');
  await expect(page.locator('#wf-answer-list')).toContainText('nextNode is not defined');
  await expect(page.locator('#wf-answer-list')).toContainText('nextNode is empty');
  await expect(page.locator('#wf-answer-list')).toContainText('nextNode is not a valid ID');
  await expect(page.locator('#wf-answer-list')).toContainText('target "unknown-node" is not defined');
  await expect(page.locator('#wf-canvas .wf-node-terminal')).toHaveCount(5);
  await expect(page.locator('#wf-state')).toBeHidden();
});

test('workflow strings and filename are rendered as text, not executable HTML', async ({ page }) => {
  const attack = '<img src=x onerror="window.__workflowXss=true"><script>window.__workflowXss=true</script>';
  const payload = baseWorkflow();
  payload.workflowName = attack;
  payload.nodes[0].question = attack;
  payload.nodes[0].answers[0].response = attack;
  payload.nodes[0].answers[0].system = attack;
  const filename = 'a & <script>.json';
  const requests = [];
  await page.route(dataPattern, request => {
    requests.push(request.request().url());
    return request.fulfill({ json: payload });
  });
  await page.goto(`/PromptSpark/Workflow/Flowchart?fileName=${encodeURIComponent(filename)}`);
  await expect(page.locator('#wf-workspace')).toBeVisible();
  await expect(page.locator('#wf-workflow-name')).toHaveText(attack);
  await expect(page.locator('#wf-selected-question')).toHaveText(attack);
  await expect(page.locator('#wf-answer-list')).toContainText(attack);
  await expect(page.locator('#workflow-explorer img, #workflow-explorer script')).toHaveCount(0);
  expect(await page.evaluate(() => window.__workflowXss)).toBeUndefined();
  expect(new URL(requests[0]).origin).toBe(new URL(page.url()).origin);
  expect(new URL(requests[0]).searchParams.get('fileName')).toBe(filename);
});

for (const viewport of [{ width: 1440, height: 900 }, { width: 402, height: 874 }, { width: 320, height: 874 }]) {
  test(`Fit respects ${viewport.width}px bounds; Reset restores 100% and origin without refetch`, async ({ page }) => {
    await page.setViewportSize(viewport);
    const payload = baseWorkflow();
    // Deliberately wider than the real example: Fit must not use a fixed minimum.
    payload.nodes = Array.from({ length: 24 }, (_, index) => ({
      id: index + 1,
      question: `Question ${index + 1}`,
      answers: [{ response: 'Next', nextNode: index === 23 ? null : index + 2 }]
    }));
    const requests = await openFixture(page, payload);
    const canvas = page.locator('#wf-canvas');
    const initialWidth = await page.locator('#wf-graph-space').evaluate(node => node.offsetWidth);
    const initialTransform = await canvas.evaluate(node => node.style.transform);
    await page.locator('#wf-zoom-in').click();
    expect(await canvas.evaluate(node => node.style.transform)).not.toBe(initialTransform);
    await page.locator('#wf-zoom-out').click();
    await page.locator('#wf-fit').click();
    const bounds = await page.locator('#wf-viewport').evaluate(node => ({
      viewport: node.clientWidth,
      scroll: node.scrollWidth,
      graph: document.querySelector('#wf-graph-space').getBoundingClientRect().width,
      document: document.documentElement.scrollWidth,
      window: window.innerWidth
    }));
    expect(bounds.graph).toBeLessThanOrEqual(bounds.viewport - 20);
    expect(bounds.scroll).toBeLessThanOrEqual(bounds.viewport + 1);
    expect(bounds.document).toBeLessThanOrEqual(bounds.window + 1);
    const zoomOut = page.locator('#wf-zoom-out');
    // Desktop Fit can still be above the manual floor; narrow Fit reaches its
    // adaptive floor immediately. Every enabled click must reduce the scale.
    for (let attempt = 0; attempt < 10 && await zoomOut.isEnabled(); attempt++) {
      const before = await page.locator('#wf-graph-space').evaluate(node => node.offsetWidth);
      await zoomOut.click();
      expect(await page.locator('#wf-graph-space').evaluate(node => node.offsetWidth)).toBeLessThan(before);
    }
    await expect(zoomOut).toBeDisabled();
    await page.locator('#wf-reset-zoom').click();
    await expect(canvas).toHaveCSS('transform', 'matrix(1, 0, 0, 1, 0, 0)');
    expect(await page.locator('#wf-graph-space').evaluate(node => node.offsetWidth)).toBe(initialWidth);
    await expect.poll(() => page.locator('#wf-viewport').evaluate(node => [node.scrollLeft, node.scrollTop])).toEqual([0, 0]);
    expect(requests).toHaveLength(1);
  });
}

test('loading is explicit and refresh uses fresh data', async ({ page }) => {
  let release;
  const gate = new Promise(resolve => { release = resolve; });
  let requests = 0;
  await page.route(dataPattern, async request => {
    requests++;
    if (requests === 1) await gate;
    const payload = baseWorkflow();
    payload.workflowName = requests === 1 ? 'First response' : 'Refreshed response';
    await request.fulfill({ json: payload });
  });
  await page.goto(route, { waitUntil: 'domcontentloaded' });
  await expect(page.locator('#workflow-explorer')).toHaveAttribute('aria-busy', 'true');
  await expect(page.locator('#wf-state')).toHaveText('Loading workflow data…');
  await expect(page.locator('#wf-refresh')).toBeDisabled();
  await expect(page.locator('#wf-workspace')).toBeHidden();
  release();
  await expect(page.locator('#wf-workflow-name')).toHaveText('First response');
  await page.locator('#wf-refresh').click();
  await expect(page.locator('#wf-workflow-name')).toHaveText('Refreshed response');
  await expect(page.locator('#wf-refresh')).toBeEnabled();
  expect(requests).toBe(2);
});

for (const failure of [
  { name: 'HTTP error', status: 503, body: 'Unavailable', message: 'HTTP 503' },
  { name: 'invalid JSON', status: 200, body: '{not json', message: 'valid JSON' },
  { name: 'invalid schema', status: 200, body: '{"nodes":{}}', message: 'nodes must be an array' },
  { name: 'duplicate normalized IDs', status: 200, body: JSON.stringify({
    nodes: [{ id: 1, question: 'One' }, { id: '1', question: 'Duplicate' }]
  }), message: 'duplicate node ID' }
]) {
  test(`${failure.name} produces an alert and retry recovers`, async ({ page }) => {
    let requests = 0;
    await page.route(dataPattern, request => {
      requests++;
      return requests === 1
        ? request.fulfill({ status: failure.status, contentType: 'application/json', body: failure.body })
        : request.fulfill({ json: baseWorkflow() });
    });
    await page.goto(route);
    await expect(page.locator('#wf-state')).toHaveAttribute('role', 'alert');
    await expect(page.locator('#wf-state')).toContainText(failure.message);
    await expect(page.locator('#wf-workspace')).toBeHidden();
    await expect(page.locator('#wf-inspector')).toBeHidden();
    await expect(page.locator('#wf-refresh')).toBeEnabled();
    await page.locator('#wf-retry').click();
    await expect(page.locator('#wf-workspace')).toBeVisible();
    await expect(page.locator('#wf-state')).toBeHidden();
    await expect(page.locator('#wf-retry')).toBeHidden();
    expect(requests).toBe(2);
  });
}

test('empty workflows show a status rather than a blank map or retry', async ({ page }) => {
  await page.route(dataPattern, request => request.fulfill({ json: { nodes: [] } }));
  await page.goto(route);
  await expect(page.locator('#wf-state')).toHaveText('This workflow contains no question steps.');
  await expect(page.locator('#wf-state')).toHaveAttribute('role', 'status');
  await expect(page.locator('#wf-question-count')).toHaveText('00');
  await expect(page.locator('#wf-workspace')).toBeHidden();
  await expect(page.locator('#wf-inspector')).toBeHidden();
  await expect(page.locator('#wf-retry')).toBeHidden();
});