import { test, expect } from '@playwright/test';
import { readFileSync } from 'node:fs';

// Execute the actual view's inline client code in Chromium. HTTP and SignalR
// are controlled fixtures; no provider request or application secret is used.
const view = readFileSync(new URL('../../src/MakeBoldSpark.Portal/Areas/PromptSpark/Views/EnhancedChatCompletion/Variant.cshtml', import.meta.url), 'utf8');
const script = [...view.matchAll(/<script>([\s\S]*?)<\/script>/g)][0][1]
  .replaceAll('@Model.Name', 'Synthetic assistant').replaceAll('@Model.Description', 'Synthetic description');

async function openChat(page) {
  const errors = [];
  page.on('pageerror', error => errors.push(error.message));
  await page.setContent(`<input name="__RequestVerificationToken" value="synthetic-token">
    <div id="messagesContainer"><div class="welcome-message">Welcome</div></div>
    <input id="messageInput"><button id="sendButton">Send</button>
    <button id="clearButton">Clear</button><button id="testConnectionBtn">Test</button>`);
  await page.addScriptTag({ content: `
    window.bootstrap = { Tooltip: class {}, Toast: class { show() {} } };
    const handlers = new Map();
    window.__hub = {
      state: 'Connected', start: () => Promise.resolve(),
      on(name, handler) { const list = handlers.get(name) || []; list.push(handler); handlers.set(name, list); },
      off(name, handler) { handlers.set(name, (handlers.get(name) || []).filter(x => x !== handler)); },
      emit(...args) { for (const handler of [...handlers.get('ReceiveMessage') || []]) handler(...args); },
      count() { return (handlers.get('ReceiveMessage') || []).length; },
      onreconnecting() {}, onreconnected() {}
    };
    window.signalR = {
      HubConnectionState: { Connected: 'Connected' },
      HubConnectionBuilder: class {
        withUrl() { return this; } withAutomaticReconnect() { return this; } build() { return window.__hub; }
      }
    };
    window.__timers = new Map();
    const realSetTimeout = window.setTimeout.bind(window);
    const realClearTimeout = window.clearTimeout.bind(window);
    window.setTimeout = (handler, delay) => {
      if (delay < 30000) return realSetTimeout(handler, delay);
      const id = 100000 + window.__timers.size;
      window.__timers.set(id, { handler, delay }); return id;
    };
    window.clearTimeout = id => { window.__timers.delete(id); realClearTimeout(id); };
    window.fetch = (url, options) => {
      window.__request = { url, method: options.method, redirect: options.redirect,
        credentials: options.credentials, fields: [...options.body.entries()] };
      return new Promise(resolve => { window.__finish = (status = 200, type = 'application/json', data = { success: true }) =>
        resolve({ ok: status < 400, status, headers: { get: () => type }, json: async () => data }); });
    };
  ` });
  await page.addScriptTag({ content: script });
  return errors;
}

test('enhanced chat binds its form and receives streaming chunks before POST completes', async ({ page }) => {
  const errors = await openChat(page);
  await page.evaluate(() => {
    window.__hub.emit('System', 'Connected', 'connection', 'conn-fixture', false);
    appendMessage('You', 'Earlier question', 'text-end');
    appendMessage('Synthetic assistant', '<p>Earlier answer</p>', 'text-start', 'old-answer');
  });
  await page.locator('#messageInput').fill('Current question');
  await page.locator('#sendButton').click();
  const request = await page.evaluate(() => window.__request);
  expect(request).toMatchObject({ url: '/promptspark/enhancedchat/sendmessage', method: 'POST', redirect: 'error', credentials: 'same-origin' });
  expect(request.fields).toEqual([
    ['message', 'Current question'], ['conversationHistory', 'Earlier question'],
    ['conversationHistory', 'Earlier answer'], ['__RequestVerificationToken', 'synthetic-token']
  ]);
  expect(await page.evaluate(() => [...window.__timers.values()].map(x => x.delay))).toEqual([100000]);
  await page.evaluate(() => window.__hub.emit('System', '<p>Synthetic answer</p>', 'conversation', 'answer', false));
  await expect(page.locator('#answer')).toHaveText('Synthetic answer');
  expect(await page.evaluate(() => window.__timers.size)).toBe(0);
  await expect(page.locator('#sendButton')).toBeDisabled();
  await page.evaluate(() => {
    window.__hub.emit('System', '<p>Synthetic answer continued</p>', 'conversation', 'answer', true);
    window.__finish();
  });
  await expect(page.locator('#answer')).toHaveText('Synthetic answer continued');
  await expect(page.locator('#sendButton')).toBeEnabled();
  expect(await page.evaluate(() => window.__hub.count())).toBe(1);
  await expect(page.locator('#messagesContainer')).not.toContainText('No response received');
  expect(errors).toEqual([]);
});

for (const [label, status, type, data, message] of [
  ['server rejection', 400, 'application/json', { error: 'Session expired. Please refresh the page.' }, 'Session expired'],
  ['redirected HTML', 200, 'text/html', {}, 'Unexpected server response']
]) {
  test(`enhanced chat reports ${label} immediately without a stale timeout`, async ({ page }) => {
    const errors = await openChat(page);
    await page.locator('#messageInput').fill('Synthetic question');
    await page.locator('#sendButton').click();
    await page.evaluate(({ status, type, data }) => window.__finish(status, type, data), { status, type, data });
    await expect(page.locator('.chat-request-error')).toContainText(message);
    await expect(page.locator('#sendButton')).toBeEnabled();
    expect(await page.evaluate(() => window.__timers.size)).toBe(0);
    expect(await page.evaluate(() => window.__hub.count())).toBe(1);
    expect(errors).toEqual([]);
  });
}
