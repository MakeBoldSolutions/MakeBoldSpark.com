import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { AuthProvider } from '../auth/AuthContext';
import { SupportSparkPage } from './SupportSparkPage';

const API = '/api/admin/supportspark';
let calls: Array<{ url: string; method: string; body?: unknown }>;
let status = 200;

beforeEach(() => {
  calls = [];
  status = 200;
  sessionStorage.setItem('makeboldspark.cms.session', JSON.stringify({ token: 'fictional-test-token', displayName: 'Fictional Editor', expiresAt: '2099-01-01T00:00:00Z' }));
  const accounts = [
    { id: 'a', email: 'ana@example.com', name: 'Fictional Ana', status: 'pending', createdAt: '2026-12-01T00:00:00Z' },
    { id: 'b', email: 'ben@example.com', name: 'Fictional Ben', status: 'active', createdAt: '2026-12-01T00:00:00Z' },
  ];
  const reports = [{ id: 7, reporterName: 'Fictional Ana', authorName: 'Fictional Ben', text: 'Fictional words', pictures: 1, reason: 'Unkind', createdAt: '2026-12-02T00:00:00Z' }];
  vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, options) => {
    const [url, method] = [String(input), options?.method ?? 'GET'];
    expect(options?.headers).toMatchObject({ Authorization: 'Bearer fictional-test-token' });
    if (method !== 'GET') calls.push({ url, method, body: options?.body ? JSON.parse(String(options.body)) : undefined });
    const data = url.endsWith('/reset-code') ? { code: 'ABCD-EFGH' } : url.endsWith('/accounts') ? accounts : reports;
    return { ok: status === 200, status: method === 'GET' || url.endsWith('/reset-code') ? status : 204, json: async () => data, text: async () => '' } as Response;
  });
});
afterEach(() => { vi.restoreAllMocks(); sessionStorage.clear(); });

const open = () => render(<AuthProvider><SupportSparkPage /></AuthProvider>);
const row = async (text: string) => within((await screen.findByText(text)).closest('tr')!);

it('approves, blocks, issues a reset code, and deletes only after confirmation', async () => {
  open();
  const user = userEvent.setup();
  const ana = await row('ana@example.com');
  expect(ana.queryByRole('button', { name: 'Password reset code' })).not.toBeInTheDocument();
  await user.click(ana.getByRole('button', { name: 'Approve' }));
  expect(await screen.findByText('Fictional Ana can now sign in.')).toBeInTheDocument();
  await user.click((await row('ben@example.com')).getByRole('button', { name: 'Block' }));
  await user.click((await row('ben@example.com')).getByRole('button', { name: 'Password reset code' }));
  expect(await screen.findByText(/ABCD-EFGH/)).toBeInTheDocument();
  const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
  await user.click((await row('ben@example.com')).getByRole('button', { name: 'Delete' }));
  confirm.mockReturnValue(true);
  await user.click((await row('ben@example.com')).getByRole('button', { name: 'Delete' }));
  expect(calls).toEqual([
    { url: `${API}/accounts/a/approve`, method: 'POST' },
    { url: `${API}/accounts/b/block`, method: 'POST' },
    { url: `${API}/accounts/b/reset-code`, method: 'POST' },
    { url: `${API}/accounts/b`, method: 'DELETE' },
  ]);
});

it('closes a report with or without removing the text', async () => {
  open();
  const user = userEvent.setup();
  await user.click(await screen.findByRole('button', { name: 'Keep and close' }));
  await screen.findByText('The report was closed.');
  await user.click(await screen.findByRole('button', { name: 'Remove and close' }));
  await screen.findByText('The text was removed and the report closed.');
  expect(calls.map((c) => c.body)).toEqual([{ removeMessage: false }, { removeMessage: true }]);
});

it('says when SupportSpark is turned off', async () => {
  status = 503;
  open();
  expect(await screen.findByText('SupportSpark accounts are turned off on this server.')).toBeInTheDocument();
});
