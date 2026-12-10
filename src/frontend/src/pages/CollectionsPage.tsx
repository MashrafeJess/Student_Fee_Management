import { useCallback, useEffect, useState } from 'react';
import { api, ApiError } from '../api/client';
import { useBranches } from '../components/BranchContext';
import { Empty, ErrorMessage, Loading } from '../components/Feedback';
import type { DailyCollection } from '../api/types';
import { formatBdDateTime, formatTaka, todayInBd } from '../lib/bdTime';

export function CollectionsPage() {
  const { branches, branchId } = useBranches();

  const [selectedBranch, setSelectedBranch] = useState<number | ''>(branchId ?? '');
  const [date, setDate] = useState(todayInBd());
  const [report, setReport] = useState<DailyCollection | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (selectedBranch === '' && branchId) setSelectedBranch(branchId);
  }, [branchId, selectedBranch]);

  const load = useCallback(async (branch: number, day: string) => {
    setLoading(true);
    setError(null);

    try {
      setReport(await api.getCollections(branch, day));
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Could not load the collection report.');
      setReport(null);
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    if (selectedBranch !== '' && date) void load(selectedBranch, date);
  }, [selectedBranch, date, load]);

  return (
    <div className="stack">
      <section className="card">
        <h2>Daily collection</h2>
        <p className="muted">
          A payment counts on the Bangladesh day it was received. A reversal counts on the day it
          was made, against the branch that took the money — so a past day&apos;s figures never
          change.
        </p>

        <div className="row">
          <label>
            <span>Branch</span>
            <select
              value={selectedBranch}
              onChange={(event) =>
                setSelectedBranch(event.target.value ? Number(event.target.value) : '')
              }
            >
              <option value="">Select a branch</option>
              {branches.map((branch) => (
                <option key={branch.id} value={branch.id}>
                  {branch.name}
                </option>
              ))}
            </select>
          </label>

          <label>
            <span>Date (Bangladesh)</span>
            <input type="date" value={date} onChange={(event) => setDate(event.target.value)} />
          </label>
        </div>

        <ErrorMessage message={error} onDismiss={() => setError(null)} />

        {selectedBranch === '' ? (
          <Empty message="Choose a branch to see its collection." />
        ) : loading ? (
          <Loading what="Loading report" />
        ) : report ? (
          <div className="totals">
            <div className="tile">
              <span className="tile-label">Payments</span>
              <span className="tile-value mono">{formatTaka(report.paymentTotal)}</span>
              <span className="muted">{report.paymentCount} receipt(s)</span>
            </div>
            <div className="tile">
              <span className="tile-label">Reversals</span>
              <span className="tile-value mono">− {formatTaka(report.reversalTotal)}</span>
              <span className="muted">{report.reversalCount} reversal(s)</span>
            </div>
            <div className="tile tile-strong">
              <span className="tile-label">Cash in hand</span>
              <span className="tile-value mono">{formatTaka(report.netTotal)}</span>
              <span className="muted">{report.branchName}</span>
            </div>
          </div>
        ) : null}
      </section>

      {report && (
        <>
          <section className="card">
            <h3>Payments on this day</h3>
            {report.payments.length === 0 ? (
              <Empty message="No money was taken at this branch on this day." />
            ) : (
              <table>
                <thead>
                  <tr>
                    <th>Receipt</th>
                    <th>Student</th>
                    <th>Received</th>
                    <th>Cashier</th>
                    <th className="right">Amount</th>
                    <th>Status</th>
                  </tr>
                </thead>
                <tbody>
                  {report.payments.map((payment) => (
                    <tr key={payment.id} className={payment.isReversed ? 'reversed' : ''}>
                      <td className="mono">{payment.receiptNo}</td>
                      <td>{payment.studentName}</td>
                      <td>{formatBdDateTime(payment.receivedAt)}</td>
                      <td>{payment.cashierName ?? '-'}</td>
                      <td className="mono right">{formatTaka(payment.amount)}</td>
                      <td>{payment.isReversed ? 'Reversed later' : 'Valid'}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </section>

          <section className="card">
            <h3>Reversals made on this day</h3>
            {report.reversals.length === 0 ? (
              <Empty message="No reversals were made on this day." />
            ) : (
              <table>
                <thead>
                  <tr>
                    <th>Receipt</th>
                    <th>Reversed</th>
                    <th>By</th>
                    <th>Reason</th>
                    <th className="right">Amount</th>
                  </tr>
                </thead>
                <tbody>
                  {report.reversals.map((reversal) => (
                    <tr key={reversal.id}>
                      <td className="mono">{reversal.receiptNo}</td>
                      <td>{formatBdDateTime(reversal.reversedAt)}</td>
                      <td>{reversal.reversedBy ?? '-'}</td>
                      <td>{reversal.reason}</td>
                      <td className="mono right">− {formatTaka(reversal.amount)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </section>
        </>
      )}
    </div>
  );
}
