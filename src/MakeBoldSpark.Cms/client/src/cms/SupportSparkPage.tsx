import { useCallback, useEffect, useState } from 'react';
import { ApiError, authedFetch } from '../api/client';
import { useAuth } from '../auth/AuthContext';

interface Account {
  id: string;
  email: string;
  name: string;
  status: 'pending' | 'active' | 'blocked';
  createdAt: string;
}

interface Report {
  id: number;
  reporterName: string;
  authorName: string;
  text: string;
  pictures: number;
  reason: string;
  createdAt: string;
}

const API = '/api/admin/supportspark';
const STATUS = { pending: 'Waiting for approval', active: 'Active', blocked: 'Blocked' } as const;

/** Who has a SupportSpark account, and what members reported. Updates cannot be browsed here. */
export function SupportSparkPage() {
  const { session } = useAuth();
  const token = session?.token ?? '';
  const [accounts, setAccounts] = useState<Account[]>([]);
  const [reports, setReports] = useState<Report[]>([]);
  const [message, setMessage] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);

  const load = useCallback(async () => {
    try {
      const [nextAccounts, nextReports] = await Promise.all([
        authedFetch<Account[]>(token, `${API}/accounts`),
        authedFetch<Report[]>(token, `${API}/reports`),
      ]);
      setAccounts(nextAccounts);
      setReports(nextReports);
    } catch (err) {
      setMessage(err instanceof ApiError && err.status === 503
        ? 'SupportSpark accounts are turned off on this server.'
        : 'Could not load SupportSpark accounts.');
    } finally {
      setLoading(false);
    }
  }, [token]);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- load() only sets state after its requests finish
    void load();
  }, [load]);

  async function change(path: string, method: 'POST' | 'DELETE', done: string, body?: object) {
    setMessage(null);
    try {
      await authedFetch<void>(token, `${API}${path}`, { method, body: body && JSON.stringify(body) });
      setMessage(done);
      await load();
    } catch {
      setMessage('That did not work. Refresh the page and try again.');
    }
  }

  async function createCode(account: Account) {
    setMessage(null);
    try {
      const { code } = await authedFetch<{ code: string }>(token, `${API}/accounts/${account.id}/reset-code`, { method: 'POST' });
      setMessage(`Reset code for ${account.name}: ${code}. It is shown only now and works once, for 24 hours. Give it to them yourself, after checking it is really them.`);
    } catch {
      setMessage('That did not work. Refresh the page and try again.');
    }
  }

  function remove(account: Account) {
    if (!window.confirm(`Delete the account of ${account.name} (${account.email}) and everything they wrote? This cannot be undone.`)) return;
    void change(`/accounts/${account.id}`, 'DELETE', `${account.name}'s account was deleted.`);
  }

  if (loading) return <p>Loading SupportSpark…</p>;

  return (
    <>
      <h1>SupportSpark</h1>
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
      <section className="cms-entity-list">
        <h2>Reports</h2>
        {reports.length === 0 ? <p>No open reports.</p> : (
          <table>
            <thead><tr><th>Reported text</th><th>Written by</th><th>Reason</th><th>Reported by</th><th>Actions</th></tr></thead>
            <tbody>
              {reports.map((report) => (
                <tr key={report.id}>
                  <td className="cms-reported-text">
                    {report.text}
                    {report.pictures > 0 && ` (${report.pictures} picture${report.pictures === 1 ? '' : 's'}, not shown)`}
                  </td>
                  <td>{report.authorName}</td>
                  <td className="cms-reported-text">{report.reason}</td>
                  <td>{report.reporterName}, {new Date(report.createdAt).toLocaleDateString()}</td>
                  <td>
                    <div className="cms-row-actions">
                      <button type="button" className="ghost" onClick={() => change(`/reports/${report.id}/resolve`, 'POST', 'The report was closed.', { removeMessage: false })}>Keep and close</button>
                      <button type="button" className="danger" onClick={() => change(`/reports/${report.id}/resolve`, 'POST', 'The text was removed and the report closed.', { removeMessage: true })}>Remove and close</button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </section>
    </>
  );
}
