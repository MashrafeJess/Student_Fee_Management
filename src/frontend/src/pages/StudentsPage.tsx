import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { api, ApiError } from '../api/client';
import { useBranches } from '../components/BranchContext';
import { Empty, ErrorMessage, Loading } from '../components/Feedback';
import type { StudentListItem } from '../api/types';
import { formatTaka } from '../lib/bdTime';

export function StudentsPage() {
  const { branches } = useBranches();

  const [search, setSearch] = useState('');
  const [branchFilter, setBranchFilter] = useState<number | ''>('');
  const [students, setStudents] = useState<StudentListItem[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(async (term: string, branchId: number | '') => {
    setLoading(true);
    setError(null);

    try {
      setStudents(await api.getStudents(term, branchId === '' ? undefined : branchId));
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Could not load the student list.');
      setStudents([]);
    } finally {
      setLoading(false);
    }
  }, []);

  // Debounced so typing a name does not fire a request per keystroke.
  useEffect(() => {
    const timer = setTimeout(() => void load(search, branchFilter), 300);
    return () => clearTimeout(timer);
  }, [search, branchFilter, load]);

  return (
    <section className="card">
      <h2>Students</h2>

      <div className="row">
        <input
          type="search"
          placeholder="Search by name or mobile"
          value={search}
          onChange={(event) => setSearch(event.target.value)}
        />
        <select
          value={branchFilter}
          onChange={(event) => setBranchFilter(event.target.value ? Number(event.target.value) : '')}
        >
          <option value="">All branches</option>
          {branches.map((branch) => (
            <option key={branch.id} value={branch.id}>
              {branch.name}
            </option>
          ))}
        </select>
      </div>

      <ErrorMessage message={error} onDismiss={() => setError(null)} />

      {loading ? (
        <Loading what="Loading students" />
      ) : students.length === 0 ? (
        <Empty
          message={
            search
              ? `No student matches "${search}".`
              : 'No students enrolled yet.'
          }
        />
      ) : (
        <table>
          <thead>
            <tr>
              <th>Name</th>
              <th>Mobile</th>
              <th>Program</th>
              <th>Branch</th>
              <th className="right">Payable</th>
              <th className="right">Paid</th>
              <th className="right">Due</th>
              <th />
            </tr>
          </thead>
          <tbody>
            {students.map((student) => (
              <tr key={student.id}>
                <td>{student.name}</td>
                <td className="mono">{student.mobile}</td>
                <td>{student.programName}</td>
                <td>{student.branchName}</td>
                <td className="mono right">{formatTaka(student.totalPayable)}</td>
                <td className="mono right">{formatTaka(student.totalPaid)}</td>
                <td className={`mono right ${student.due > 0 ? 'due' : 'settled'}`}>
                  {formatTaka(student.due)}
                </td>
                <td>
                  <Link to={`/students/${student.id}`}>Details</Link>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </section>
  );
}
