import { MemberAccountsPage, type Change } from './MemberAccountsPage';

interface Report {
  id: number;
  reporterName: string;
  authorName: string;
  text: string;
  pictures: number;
  reason: string;
  createdAt: string;
}

/** Who has a SupportSpark account, and what members reported. Updates cannot be browsed here. */
export function SupportSparkPage() {
  return <MemberAccountsPage<Report[]> app="SupportSpark" content="everything they wrote" extra={{ path: '/reports', render: renderReports }} />;
}

function renderReports(reports: Report[], change: Change) {
  return (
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
  );
}
