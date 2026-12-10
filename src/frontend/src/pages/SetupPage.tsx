import { useCallback, useEffect, useState } from 'react';
import { api, ApiError } from '../api/client';
import { useBranches } from '../components/BranchContext';
import { ErrorMessage, Loading, SuccessMessage } from '../components/Feedback';
import type { Program } from '../api/types';
import { formatTaka } from '../lib/bdTime';

interface CourseDraft {
  name: string;
  fee: string;
}

export function SetupPage() {
  const { branches, reload: reloadBranches, loading: branchesLoading } = useBranches();

  const [branchName, setBranchName] = useState('');
  const [branchBusy, setBranchBusy] = useState(false);
  const [branchError, setBranchError] = useState<string | null>(null);
  const [branchDone, setBranchDone] = useState<string | null>(null);

  const [programs, setPrograms] = useState<Program[]>([]);
  const [programsLoading, setProgramsLoading] = useState(true);
  const [programsError, setProgramsError] = useState<string | null>(null);

  const [programName, setProgramName] = useState('');
  const [courses, setCourses] = useState<CourseDraft[]>([{ name: '', fee: '' }]);
  const [programBusy, setProgramBusy] = useState(false);
  const [programError, setProgramError] = useState<string | null>(null);
  const [programDone, setProgramDone] = useState<string | null>(null);

  const [feeDrafts, setFeeDrafts] = useState<Record<number, string>>({});
  const [feeBusy, setFeeBusy] = useState<number | null>(null);
  const [feeError, setFeeError] = useState<string | null>(null);
  const [feeDone, setFeeDone] = useState<string | null>(null);

  const loadPrograms = useCallback(async () => {
    setProgramsLoading(true);
    setProgramsError(null);

    try {
      setPrograms(await api.getPrograms());
    } catch (err) {
      setProgramsError(err instanceof ApiError ? err.message : 'Could not load programs.');
    } finally {
      setProgramsLoading(false);
    }
  }, []);

  useEffect(() => {
    void loadPrograms();
  }, [loadPrograms]);

  async function submitBranch(event: React.FormEvent) {
    event.preventDefault();
    if (branchBusy) return;

    setBranchBusy(true);
    setBranchError(null);
    setBranchDone(null);

    try {
      const created = await api.createBranch(branchName);
      setBranchDone(
        `Branch "${created.name}" created with code ${String(created.code).padStart(3, '0')}. Its receipts will start with ${String(created.code).padStart(3, '0')}.`,
      );
      setBranchName('');
      await reloadBranches();
    } catch (err) {
      setBranchError(err instanceof ApiError ? err.message : 'Could not create the branch.');
    } finally {
      setBranchBusy(false);
    }
  }

  async function submitProgram(event: React.FormEvent) {
    event.preventDefault();
    if (programBusy) return;

    setProgramBusy(true);
    setProgramError(null);
    setProgramDone(null);

    const rows = courses.filter((c) => c.name.trim() !== '' || c.fee.trim() !== '');

    if (rows.length === 0) {
      setProgramError('Add at least one course with a name and a fee.');
      setProgramBusy(false);
      return;
    }

    const invalid = rows.find((c) => c.name.trim() === '' || !/^\d+$/.test(c.fee.trim()));

    if (invalid) {
      setProgramError('Every course needs a name and a whole-taka fee (no decimals).');
      setProgramBusy(false);
      return;
    }

    try {
      const created = await api.createProgram(
        programName,
        rows.map((c) => ({ name: c.name.trim(), fee: Number(c.fee) })),
      );
      setProgramDone(`Program "${created.name}" created with ${created.courses.length} course(s).`);
      setProgramName('');
      setCourses([{ name: '', fee: '' }]);
      await loadPrograms();
    } catch (err) {
      setProgramError(err instanceof ApiError ? err.message : 'Could not create the program.');
    } finally {
      setProgramBusy(false);
    }
  }

  async function saveFee(courseId: number, courseName: string) {
    if (feeBusy !== null) return;

    const raw = (feeDrafts[courseId] ?? '').trim();

    if (!/^\d+$/.test(raw)) {
      setFeeError(`Fee for "${courseName}" must be a whole number of taka.`);
      return;
    }

    setFeeBusy(courseId);
    setFeeError(null);
    setFeeDone(null);

    try {
      const updated = await api.updateCourseFee(courseId, Number(raw));
      setFeeDone(
        `Fee for "${updated.name}" is now ${formatTaka(updated.fee)}. Students already enrolled keep their old fee.`,
      );
      setFeeDrafts((current) => {
        const next = { ...current };
        delete next[courseId];
        return next;
      });
      await loadPrograms();
    } catch (err) {
      setFeeError(err instanceof ApiError ? err.message : 'Could not change the fee.');
    } finally {
      setFeeBusy(null);
    }
  }

  return (
    <div className="stack">
      <section className="card">
        <h2>Branches</h2>
        <p className="muted">
          A branch gets a 3-digit code automatically. That code is the first three digits of every
          receipt the branch issues.
        </p>

        <ErrorMessage message={branchError} onDismiss={() => setBranchError(null)} />
        <SuccessMessage message={branchDone} onDismiss={() => setBranchDone(null)} />

        <form className="row" onSubmit={submitBranch}>
          <input
            type="text"
            placeholder="Branch name, e.g. Dhaka Main"
            value={branchName}
            onChange={(event) => setBranchName(event.target.value)}
            maxLength={200}
            required
          />
          <button type="submit" disabled={branchBusy}>
            {branchBusy ? 'Creating…' : 'Create branch'}
          </button>
        </form>

        {branchesLoading ? (
          <Loading what="Loading branches" />
        ) : branches.length === 0 ? (
          <p className="muted">No branches yet.</p>
        ) : (
          <table>
            <thead>
              <tr>
                <th>Code</th>
                <th>Name</th>
              </tr>
            </thead>
            <tbody>
              {branches.map((branch) => (
                <tr key={branch.id}>
                  <td className="mono">{String(branch.code).padStart(3, '0')}</td>
                  <td>{branch.name}</td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </section>

      <section className="card">
        <h2>New program</h2>

        <ErrorMessage message={programError} onDismiss={() => setProgramError(null)} />
        <SuccessMessage message={programDone} onDismiss={() => setProgramDone(null)} />

        <form onSubmit={submitProgram} className="stack">
          <label>
            <span>Program name</span>
            <input
              type="text"
              placeholder="Web Development - Spring 2027 Batch"
              value={programName}
              onChange={(event) => setProgramName(event.target.value)}
              maxLength={200}
              required
            />
          </label>

          <div className="stack-tight">
            <span className="label">Courses</span>
            {courses.map((course, index) => (
              <div className="row" key={index}>
                <input
                  type="text"
                  placeholder="Course name"
                  value={course.name}
                  onChange={(event) =>
                    setCourses((current) =>
                      current.map((c, i) => (i === index ? { ...c, name: event.target.value } : c)),
                    )
                  }
                  maxLength={200}
                />
                <input
                  type="number"
                  min="0"
                  step="1"
                  placeholder="Fee in taka"
                  value={course.fee}
                  onChange={(event) =>
                    setCourses((current) =>
                      current.map((c, i) => (i === index ? { ...c, fee: event.target.value } : c)),
                    )
                  }
                />
                <button
                  type="button"
                  className="secondary"
                  onClick={() => setCourses((current) => current.filter((_, i) => i !== index))}
                  disabled={courses.length === 1}
                >
                  Remove
                </button>
              </div>
            ))}
            <button
              type="button"
              className="secondary"
              onClick={() => setCourses((current) => [...current, { name: '', fee: '' }])}
            >
              Add another course
            </button>
          </div>

          <div>
            <button type="submit" disabled={programBusy}>
              {programBusy ? 'Creating…' : 'Create program'}
            </button>
          </div>
        </form>
      </section>

      <section className="card">
        <h2>Programs and course fees</h2>
        <p className="muted">
          Changing a fee only affects students enrolled after the change.
        </p>

        <ErrorMessage message={feeError} onDismiss={() => setFeeError(null)} />
        <SuccessMessage message={feeDone} onDismiss={() => setFeeDone(null)} />
        <ErrorMessage message={programsError} onDismiss={() => setProgramsError(null)} />

        {programsLoading ? (
          <Loading what="Loading programs" />
        ) : programs.length === 0 ? (
          <p className="muted">No programs yet.</p>
        ) : (
          programs.map((program) => (
            <div key={program.id} className="program-block">
              <h3>{program.name}</h3>
              <table>
                <thead>
                  <tr>
                    <th>Course</th>
                    <th>Current fee</th>
                    <th>New fee</th>
                    <th />
                  </tr>
                </thead>
                <tbody>
                  {program.courses.map((course) => (
                    <tr key={course.id}>
                      <td>{course.name}</td>
                      <td className="mono">{formatTaka(course.fee)}</td>
                      <td>
                        <input
                          type="number"
                          min="0"
                          step="1"
                          value={feeDrafts[course.id] ?? ''}
                          placeholder={String(course.fee)}
                          onChange={(event) =>
                            setFeeDrafts((current) => ({
                              ...current,
                              [course.id]: event.target.value,
                            }))
                          }
                        />
                      </td>
                      <td>
                        <button
                          type="button"
                          onClick={() => void saveFee(course.id, course.name)}
                          disabled={feeBusy === course.id || !(feeDrafts[course.id] ?? '').trim()}
                        >
                          {feeBusy === course.id ? 'Saving…' : 'Change fee'}
                        </button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          ))
        )}
      </section>
    </div>
  );
}
