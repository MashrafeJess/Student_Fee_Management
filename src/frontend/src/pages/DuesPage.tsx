import { useCallback, useEffect, useState } from 'react';
import { api, ApiError } from '../api/client';
import { useBranches } from '../components/BranchContext';
import { Empty, ErrorMessage, Loading } from '../components/Feedback';
import type { BranchDueReport } from '../api/types';
import { formatTaka } from '../lib/bdTime';

export function DuesPage() {
  const { branches, branchId } = useBranches();

  const [selectedBranch, setSelectedBranch] = useState<number | ''>(branchId ?? '');
  const [onlyWithDue, setOnlyWithDue] = useState(true);
  const [report, setReport] = useState<BranchDueReport | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(async (branch: number, filtered: boolean) => {
    setLoading(true);
    setError(null);

    try {
      setReport(await api.getBranchDues(branch, filtered));
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Could not load the due report.');
      setReport(null);
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    if (selectedBranch !== '') void load(selectedBranch, onlyWithDue);
  }, [selectedBranch, onlyWithDue, load]);

  return (
    <section className="card">
      <h2>Branch dues by program</h2>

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

        <label className="check-row">
          <input
            type="checkbox"
            checked={onlyWithDue}
            onChange={(event) => setOnlyWithDue(event.target.checked)}
          />
          <span>Only students who still owe</span>
        </label>
      </div>

      <ErrorMessage message={error} onDismiss={() => setError(null)} />

      {selectedBranch === '' ? (
        <Empty message="Choose a branch to see its dues." />
      ) : loading ? (
        <Loading what="Loading dues" />
      ) : report ? (
        <>
          <div className="totals">
            <div className="tile">
              <span className="tile-label">Students</span>
              <span className="tile-value mono">{report.studentCount}</span>
            </div>
            <div className="tile">
              <span className="tile-label">Total payable</span>
              <span className="tile-value mono">{formatTaka(report.totalPayable)}</span>
            </div>
            <div className="tile tile-due">
              <span className="tile-label">Total due</span>
              <span className="tile-value mono">{formatTaka(report.totalDue)}</span>
              <span className="muted">{report.branchName}</span>
            </div>
          </div>

          {report.programs.length === 0 ? (
            <Empty message="No students match at this branch." />
          ) : (
            <table>
              <thead>
                <tr>
                  <th>Program</th>
                  <th className="right">Students</th>
                  <th className="right">Payable</th>
                  <th className="right">Paid</th>
                  <th className="right">Due</th>
                </tr>
              </thead>
              <tbody>
                {report.programs.map((program) => (
                  <tr key={program.programId}>
                    <td>{program.programName}</td>
                    <td className="mono right">{program.studentCount}</td>
                    <td className="mono right">{formatTaka(program.totalPayable)}</td>
                    <td className="mono right">{formatTaka(program.totalPaid)}</td>
                    <td className="mono right due">{formatTaka(program.totalDue)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </>
      ) : null}
    </section>
  );
}
