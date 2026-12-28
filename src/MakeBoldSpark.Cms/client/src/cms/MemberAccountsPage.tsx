import { useCallback, useEffect, useState, type ReactNode } from 'react';
import { ApiError, authedFetch } from '../api/client';
import { useAuth } from '../auth/AuthContext';

interface Account {
  id: string;
  email: string;
  name: string;
  status: 'pending' | 'active' | 'blocked';
  createdAt: string;
}

const STATUS = { pending: 'Waiting for approval', active: 'Active', blocked: 'Blocked' } as const;

export type Change = (path: string, method: 'POST' | 'DELETE', done: string, body?: object) => Promise<void>;

interface Props<T> {
  /** The app's name, as its administrator routes spell it in lower case. */
  app: string;
  /** What is lost with an account, such as "everything they wrote". */
  content: string;
  /** Anything else this app's administrators handle. */
  extra?: { path: string; render: (data: T, change: Change) => ReactNode };
}

/** Who has an account in one app. What members saved or wrote cannot be browsed here. */
export function MemberAccountsPage<T = never>({ app, content, extra }: Props<T>) {
  const { session } = useAuth();
  const token = session?.token ?? '';
  const api = `/api/admin/${app.toLowerCase()}`;
  const extraPath = extra?.path;
  const [accounts, setAccounts] = useState<Account[]>([]);
  const [extraData, setExtraData] = useState<T | null>(null);
  const [message, setMessage] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);

  const load = useCallback(async () => {
    try {
      const [nextAccounts, nextExtra] = await Promise.all([
        authedFetch<Account[]>(token, `${api}/accounts`),
        extraPath ? authedFetch<T>(token, `${api}${extraPath}`) : null,
      ]);
      setAccounts(nextAccounts);
      setExtraData(nextExtra);
    } catch (err) {
      setMessage(err instanceof ApiError && err.status === 503
        ? `${app} accounts are turned off on this server.`
        : `Could not load ${app} accounts.`);
    } finally {
      setLoading(false);
    }
  }, [token, api, app, extraPath]);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- load() only sets state after its requests finish
    void load();
  }, [load]);

  const change: Change = async (path, method, done, body) => {
    setMessage(null);
    try {
      await authedFetch<void>(token, `${api}${path}`, { method, body: body && JSON.stringify(body) });
      setMessage(done);
      await load();
    } catch {
      setMessage('That did not work. Refresh the page and try again.');
    }
  };

  async function createCode(account: Account) {
    setMessage(null);
    try {
      const { code } = await authedFetch<{ code: string }>(token, `${api}/accounts/${account.id}/reset-code`, { method: 'POST' });
      setMessage(`Reset code for ${account.name}: ${code}. It is shown only now and works once, for 24 hours. Give it to them yourself, after checking it is really them.`);
    } catch {
      setMessage('That did not work. Refresh the page and try again.');
    }
  }

  function remove(account: Account) {
    if (!window.confirm(`Delete the account of ${account.name} (${account.email}) and ${content}? This cannot be undone.`)) return;
    void change(`/accounts/${account.id}`, 'DELETE', `${account.name}'s account was deleted.`);
  }

  if (loading) return <p>Loading {app}…</p>;

  return (
    <>
      <h1>{app}</h1>
      {message && <p role="status">{message}</p>}
      <section className="cms-entity-list">
        <h2>Accounts</h2>
        <p>Approve only people you know: their email address has not been checked.</p>
        {accounts.length === 0 ? <p>No accounts yet.</p> : (
          <table>
            <thead><tr><th>Name</th><th className="cms-nowrap">Email</th><th className="cms-nowrap">Requested</th><th className="cms-nowrap">Status</th><th>Actions</th></tr></thead>
            <tbody>
              {accounts.map((account) => (
                <tr key={account.id}>
                  <td>{account.name}</td>
                  <td className="cms-nowrap">{account.email}</td>
                  <td className="cms-nowrap">{new Date(account.createdAt).toLocaleDateString()}</td>
                  <td className="cms-nowrap">{STATUS[account.status]}</td>
                  <td>
                    <div className="cms-row-actions">
                      {account.status !== 'active' && (
                        <button type="button" className="primary" onClick={() => change(`/accounts/${account.id}/approve`, 'POST', `${account.name} can now sign in.`)}>
                          {account.status === 'pending' ? 'Approve' : 'Unblock'}
                        </button>
                      )}
                      {account.status === 'active' && (
                        <>
                          <button type="button" className="ghost" onClick={() => createCode(account)}>Password reset code</button>
                          <button type="button" className="ghost" onClick={() => change(`/accounts/${account.id}/block`, 'POST', `${account.name} is blocked and signed out.`)}>Block</button>
                        </>
                      )}
                      <button type="button" className="danger" onClick={() => remove(account)}>Delete</button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </section>
      {extra && extraData && extra.render(extraData, change)}
    </>
  );
}
