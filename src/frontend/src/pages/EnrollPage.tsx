import { useEffect, useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { api, ApiError } from '../api/client';
import { useBranches } from '../components/BranchContext';
import { NoBranchSelected } from '../components/BranchSelector';
import { ErrorMessage, Loading } from '../components/Feedback';
import type { Program, StudentDetails } from '../api/types';
import { formatTaka } from '../lib/bdTime';

/** Same rule as the server: round half up, so 87.5 becomes 88. */
function roundHalfUp(value: number): number {
  return Math.floor(value + 0.5);
}

export function EnrollPage() {
  const { branchId, branch } = useBranches();

  const [programs, setPrograms] = useState<Program[]>([]);
  const [programsLoading, setProgramsLoading] = useState(true);
  const [loadError, setLoadError] = useState<string | null>(null);

  const [name, setName] = useState('');
  const [mobile, setMobile] = useState('');
  const [programId, setProgramId] = useState<number | ''>('');
  const [courseIds, setCourseIds] = useState<number[]>([]);
  const [discount, setDiscount] = useState('0');

  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [saved, setSaved] = useState<StudentDetails | null>(null);

  useEffect(() => {
    void (async () => {
      try {
        setPrograms(await api.getPrograms());
      } catch (err) {
        setLoadError(err instanceof ApiError ? err.message : 'Could not load programs.');
      } finally {
        setProgramsLoading(false);
      }
    })();
  }, []);

  const program = programs.find((p) => p.id === programId) ?? null;

  const preview = useMemo(() => {
    if (!program) return null;

    const chosen = program.courses.filter((c) => courseIds.includes(c.id));
    const totalFee = chosen.reduce((sum, c) => sum + c.fee, 0);
    const percent = Number(discount);

    if (!Number.isFinite(percent) || percent < 0 || percent > 100) return null;

    const discountAmount = roundHalfUp((totalFee * percent) / 100);

    return { chosen, totalFee, discountAmount, payable: totalFee - discountAmount };
  }, [program, courseIds, discount]);

  function toggleCourse(courseId: number) {
    setCourseIds((current) =>
      current.includes(courseId)
        ? current.filter((id) => id !== courseId)
        : [...current, courseId],
    );
  }

  async function submit(event: React.FormEvent) {
    event.preventDefault();
    if (busy || !branchId) return;

    setError(null);

    if (!programId) {
      setError('Choose a program.');
      return;
    }

    if (courseIds.length === 0) {
      setError('Choose at least one course.');
      return;
    }

    const percent = Number(discount);

    if (!Number.isFinite(percent) || percent < 0 || percent > 100) {
      setError('Discount must be between 0 and 100.');
      return;
    }

    if (Math.round(percent * 100) !== percent * 100) {
      setError('Discount can have at most two decimal places.');
      return;
    }

    setBusy(true);

    try {
      const student = await api.enrollStudent({
        branchId,
        programId: Number(programId),
        name,
        mobile,
        courseIds,
        discountPercent: percent,
      });

      setSaved(student);
      setName('');
      setMobile('');
      setCourseIds([]);
      setDiscount('0');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Could not save the enrolment.');
    } finally {
      setBusy(false);
    }
  }

  if (!branchId) return <NoBranchSelected />;

  return (
    <div className="stack">
      <section className="card">
        <h2>Enrol a student</h2>
        <p className="muted">Enrolling at {branch?.name}.</p>

        <ErrorMessage message={loadError} onDismiss={() => setLoadError(null)} />
        <ErrorMessage message={error} onDismiss={() => setError(null)} />

        {programsLoading ? (
          <Loading what="Loading programs" />
        ) : programs.length === 0 ? (
          <p className="muted">
            There are no programs yet. Create one on the <Link to="/setup">Setup</Link> screen first.
          </p>
        ) : (
          <form onSubmit={submit} className="stack">
            <div className="grid-2">
              <label>
                <span>Student name</span>
                <input
                  type="text"
                  value={name}
                  onChange={(event) => setName(event.target.value)}
                  maxLength={200}
                  required
                />
              </label>

              <label>
                <span>Mobile</span>
                <input
                  type="tel"
                  value={mobile}
                  onChange={(event) => setMobile(event.target.value)}
                  maxLength={20}
                  required
                />
              </label>
            </div>

            <label>
              <span>Program</span>
              <select
                value={programId}
                onChange={(event) => {
                  setProgramId(event.target.value ? Number(event.target.value) : '');
                  setCourseIds([]);
                }}
                required
              >
                <option value="">Select a program</option>
                {programs.map((p) => (
                  <option key={p.id} value={p.id}>
                    {p.name}
                  </option>
                ))}
              </select>
            </label>

            {program && (
              <div className="stack-tight">
                <span className="label">Courses (choose one or more)</span>
                {program.courses.length === 0 ? (
                  <p className="muted">This program has no courses.</p>
                ) : (
                  program.courses.map((course) => (
                    <label key={course.id} className="check-row">
                      <input
                        type="checkbox"
                        checked={courseIds.includes(course.id)}
                        onChange={() => toggleCourse(course.id)}
                      />
                      <span>{course.name}</span>
                      <span className="mono">{formatTaka(course.fee)}</span>
                    </label>
                  ))
                )}
              </div>
            )}

            <label className="narrow">
              <span>Discount %</span>
              <input
                type="number"
                min="0"
                max="100"
                step="0.01"
                value={discount}
                onChange={(event) => setDiscount(event.target.value)}
                required
              />
            </label>

            {preview && preview.chosen.length > 0 && (
              <div className="preview">
                <strong>Before saving</strong>
                <table>
                  <tbody>
                    {preview.chosen.map((course) => (
                      <tr key={course.id}>
                        <td>{course.name}</td>
                        <td className="mono right">{formatTaka(course.fee)}</td>
                      </tr>
                    ))}
                    <tr>
                      <td>Total fee</td>
                      <td className="mono right">{formatTaka(preview.totalFee)}</td>
                    </tr>
                    <tr>
                      <td>Discount ({discount}%)</td>
                      <td className="mono right">− {formatTaka(preview.discountAmount)}</td>
                    </tr>
                    <tr className="total-row">
                      <td>Payable</td>
                      <td className="mono right">{formatTaka(preview.payable)}</td>
                    </tr>
                  </tbody>
                </table>
              </div>
            )}

            <div>
              <button type="submit" disabled={busy}>
                {busy ? 'Saving…' : 'Save enrolment'}
              </button>
            </div>
          </form>
        )}
      </section>

      {saved && (
        <section className="card">
          <h2>Enrolled: {saved.name}</h2>
          <p className="muted">
            {saved.mobile} · {saved.programName} · {saved.branchName}
          </p>

          <table>
            <thead>
              <tr>
                <th>Course</th>
                <th className="right">Fee</th>
              </tr>
            </thead>
            <tbody>
              {saved.courses.map((course) => (
                <tr key={course.courseId}>
                  <td>{course.courseName}</td>
                  <td className="mono right">{formatTaka(course.fee)}</td>
                </tr>
              ))}
              <tr>
                <td>Total fee</td>
                <td className="mono right">{formatTaka(saved.totalFee)}</td>
              </tr>
              <tr>
                <td>Discount ({saved.discountPercent}%)</td>
                <td className="mono right">− {formatTaka(saved.discountAmount)}</td>
              </tr>
              <tr className="total-row">
                <td>Payable</td>
                <td className="mono right">{formatTaka(saved.totalPayable)}</td>
              </tr>
            </tbody>
          </table>

          <p>
            <Link to={`/students/${saved.id}`}>Open student details to take money →</Link>
          </p>
        </section>
      )}
    </div>
  );
}
