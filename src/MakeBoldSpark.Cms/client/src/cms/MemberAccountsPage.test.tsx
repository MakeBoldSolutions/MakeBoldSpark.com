import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { AuthProvider } from '../auth/AuthContext';
import { MemberAccountsPage } from './MemberAccountsPage';

const API = '/api/admin/museumspark';
let calls: string[];
let status = 200;

beforeEach(() => {
  calls = [];
  status = 200;
  sessionStorage.setItem('makeboldspark.cms.session', JSON.stringify({ token: 'fictional-test-token', displayName: 'Fictional Editor', expiresAt: '2099-01-01T00:00:00Z' }));
  vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, options) => {
    const method = options?.method ?? 'GET';
    calls.push(`${method} ${String(input)}`);
    const data = [{ id: 'a', email: 'ana@example.com', name: 'Fictional Ana', status: 'pending', createdAt: '2026-12-01T00:00:00Z' }];
    return { ok: status === 200, status: method === 'GET' ? status : 204, json: async () => data, text: async () => '' } as Response;
  });
});
afterEach(() => { vi.restoreAllMocks(); sessionStorage.clear(); });

const open = () => render(<AuthProvider><MemberAccountsPage app="MuseumSpark" content="everything they saved" /></AuthProvider>);

it('manages accounts through its own app only, and asks for nothing else', async () => {
  open();
  const user = userEvent.setup();
  await user.click(await screen.findByRole('button', { name: 'Approve' }));
  await screen.findByText('Fictional Ana can now sign in.');
  const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);
  await user.click(screen.getByRole('button', { name: 'Delete' }));
  await screen.findByText("Fictional Ana's account was deleted.");
  expect(confirm.mock.calls[0][0]).toContain('and everything they saved?');
  expect(new Set(calls)).toEqual(new Set([`GET ${API}/accounts`, `POST ${API}/accounts/a/approve`, `DELETE ${API}/accounts/a`]));
  expect(screen.queryByText('Reports')).not.toBeInTheDocument();
});

it('says when MuseumSpark accounts are turned off', async () => {
  status = 503;
  open();
  expect(await screen.findByText('MuseumSpark accounts are turned off on this server.')).toBeInTheDocument();
});
