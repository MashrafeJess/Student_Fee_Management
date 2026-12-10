import { useCallback, useEffect, useRef, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { api, ApiError, newIdempotencyKey } from '../api/client';
import { useBranches } from '../components/BranchContext';
import { Empty, ErrorMessage, Loading, SuccessMessage } from '../components/Feedback';
import type { StudentDetails } from '../api/types';
import { bdInputToUtcIso, formatBdDateTime, formatTaka, nowForBdInput } from '../lib/bdTime';

export function StudentDetailsPage() {
  const { studentId } = useParams<{ studentId: string }>();
  const id = Number(studentId);
  const { branchId, branch, branches } = useBranches();

  const [student, setStudent] = useState<StudentDetails | null>(null);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState<string | null>(null);

  const [amount, setAmount] = useState('');
  const [cashier, setCashier] = useState('');
  const [useCustomTime, setUseCustomTime] = useState(false);
  const [receivedAt, setReceivedAt] = useState(nowForBdInput());
  const [payBusy, setPayBusy] = useState(false);
  const [payError, setPayError] = useState<string | null>(null);
  const [payDone, setPayDone] = useState<string | null>(null);

  // One key per attempt. It survives a failed retry of the SAME attempt, so the server can tell a
  // retry apart from a genuine second payment; it is replaced once a payment succeeds.
  const payKey = useRef(newIdempotencyKey());

  const [reverseFor, setReverseFor] = useState<number | null>(null);
  const [reason, setReason] = useState('');
  const [reverseBusy, setReverseBusy] = useState(false);
  const [reverseError, setReverseError] = useState<string | null>(null);
  const reverseKey = useRef(newIdempotencyKey());

  const load = useCallback(async () => {
    setLoading(true);
    setLoadError(null);

    try {
      setStudent(await api.getStudent(id));
    } catch (err) {
      setLoadError(err instanceof ApiError ? err.message : 'Could not load this student.');
      setStudent(null);
    } finally {
      setLoading(false);
    }
  }, [id]);

  useEffect(() => {
    if (Number.isFinite(id)) void load();
  }, [id, load]);

  async function takeMoney(event: React.FormEvent) {
    event.preventDefault();

    // Guard against a second click landing before the first request returns.
    if (payBusy) return;

    setPayError(null);
    setPayDone(null);

    if (!branchId) {
      setPayError('Choose your branch at the top of the page first.');
      return;
    }

    if (!/^\d+$/.test(amount.trim()) || Number(amount) <= 0) {
      setPayError('Enter the amount as a whole number of taka, more than zero.');
      return;
    }

    let receivedAtIso: string | undefined;

    if (useCustomTime) {
      try {
        receivedAtIso = bdInputToUtcIso(receivedAt);
      } catch {
        setPayError('Enter a valid date and time for when the money was received.');
        return;
      }

      if (new Date(receivedAtIso).getTime() > Date.now()) {
        setPayError('The time money was received cannot be in the future.');
        return;
      }
    }

    setPayBusy(true);

    try {
      const payment = await api.takePayment(
        id,
        {
          branchId,
          amount: Number(amount),
          receivedAt: receivedAtIso,
          cashierName: cashier.trim() || undefined,
        },
        payKey.current,
      );

      setPayDone(
        `Received ${formatTaka(payment.amount)}. Receipt ${payment.receiptNo} (${payment.branchName}).`,
      );
      setAmount('');
      setUseCustomTime(false);
      setReceivedAt(nowForBdInput());
      payKey.current = newIdempotencyKey();
      await load();
    } catch (err) {
      setPayError(err instanceof ApiError ? err.message : 'Could not take the payment.');
    } finally {
      setPayBusy(false);
    }
  }

  async function reverse(paymentId: number) {
    if (reverseBusy) return;

    setReverseError(null);

    if (reason.trim().length === 0) {
      setReverseError('Write why this payment is being reversed.');
      return;
    }

    setReverseBusy(true);

    try {
      await api.reversePayment(paymentId, reason.trim(), reverseKey.current);
      reverseKey.current = newIdempotencyKey();
      setReverseFor(null);
      setReason('');
      setPayDone('The payment was reversed. The due has gone back up by that amount.');
      await load();
    } catch (err) {
      setReverseError(err instanceof ApiError ? err.message : 'Could not reverse the payment.');
    } finally {
      setReverseBusy(false);
    }
  }

  if (loading) return <Loading what="Loading student" />;

  if (loadError || !student) {
    return (
      <section className="card">
        <ErrorMessage message={loadError ?? 'This student could not be found.'} />
        <Link to="/students">← Back to the student list</Link>
      </section>
    );
  }

  const settled = student.due <= 0;

  return (
    <div className="stack">
      <section className="card">
        <Link to="/students">← All students</Link>
        <h2>{student.name}</h2>
        <p className="muted">
          {student.mobile} · {student.programName} · enrolled at {student.branchName} on{' '}
          {formatBdDateTime(student.enrolledAt)}
        </p>

        <div className="grid-2">
          <table>
            <thead>
              <tr>
                <th>Course</th>
                <th className="right">Fee at enrolment</th>
              </tr>
            </thead>
            <tbody>
              {student.courses.map((course) => (
                <tr key={course.courseId}>
                  <td>{course.courseName}</td>
                  <td className="mono right">{formatTaka(course.fee)}</td>
                </tr>
              ))}
              <tr>
                <td>Total fee</td>
                <td className="mono right">{formatTaka(student.totalFee)}</td>
              </tr>
              <tr>
                <td>Discount ({student.discountPercent}%)</td>
                <td className="mono right">− {formatTaka(student.discountAmount)}</td>
              </tr>
              <tr className="total-row">
                <td>Payable</td>
                <td className="mono right">{formatTaka(student.totalPayable)}</td>
              </tr>
            </tbody>
          </table>

          <div className="totals-column">
            <div className="tile">
              <span className="tile-label">Total paid</span>
              <span className="tile-value mono">{formatTaka(student.totalPaid)}</span>
            </div>
            <div className={`tile ${settled ? 'tile-settled' : 'tile-due'}`}>
              <span className="tile-label">Due</span>
              <span className="tile-value mono">{formatTaka(student.due)}</span>
              <span className="muted">{settled ? 'Fully paid' : 'Still owing'}</span>
            </div>
          </div>
        </div>
      </section>

      <section className="card">
        <h3>Take money</h3>

        <ErrorMessage message={payError} onDismiss={() => setPayError(null)} />
        <SuccessMessage message={payDone} onDismiss={() => setPayDone(null)} />

        {!branchId && (
          <div className="alert alert-warning">
            Choose your branch at the top of the page before taking money.
          </div>
        )}

        {settled ? (
          <Empty message="This student has nothing left to pay." />
        ) : (
          <form onSubmit={takeMoney} className="stack">
            <p className="muted">
              Taking money at <strong>{branch?.name ?? 'no branch selected'}</strong>. At most{' '}
              {formatTaka(student.due)} can be taken.
            </p>

            <div className="grid-2">
              <label>
                <span>Amount (taka)</span>
                <input
                  type="number"
                  min="1"
                  step="1"
                  max={student.due}
                  value={amount}
                  onChange={(event) => setAmount(event.target.value)}
                  required
                />
              </label>

              <label>
                <span>Cashier name (optional)</span>
                <input
                  type="text"
                  value={cashier}
                  onChange={(event) => setCashier(event.target.value)}
                  maxLength={100}
                />
              </label>
            </div>

            <label className="check-row">
              <input
                type="checkbox"
                checked={useCustomTime}
                onChange={(event) => {
                  setUseCustomTime(event.target.checked);
                  if (event.target.checked) setReceivedAt(nowForBdInput());
                }}
              />
              <span>Money was received at a different time</span>
            </label>

            {useCustomTime && (
              <label className="narrow">
                <span>Received at (Bangladesh time)</span>
                <input
                  type="datetime-local"
                  value={receivedAt}
                  max={nowForBdInput()}
                  onChange={(event) => setReceivedAt(event.target.value)}
                />
              </label>
            )}

            <div>
              <button type="submit" disabled={payBusy || !branchId}>
                {payBusy ? 'Taking…' : 'Take money'}
              </button>
            </div>
          </form>
        )}
      </section>

      <section className="card">
        <h3>Payments</h3>

        {student.payments.length === 0 ? (
          <Empty message="No money has been taken from this student yet." />
        ) : (
          <table>
            <thead>
              <tr>
                <th>Receipt</th>
                <th>Received</th>
                <th>Branch</th>
                <th>Cashier</th>
                <th className="right">Amount</th>
                <th>Status</th>
                <th />
              </tr>
            </thead>
            <tbody>
              {student.payments.map((payment) => (
                <tr key={payment.id} className={payment.isReversed ? 'reversed' : ''}>
                  <td className="mono">{payment.receiptNo}</td>
                  <td>{formatBdDateTime(payment.receivedAt)}</td>
                  <td>{payment.branchName}</td>
                  <td>{payment.cashierName ?? '-'}</td>
                  <td className="mono right">{formatTaka(payment.amount)}</td>
                  <td>{payment.isReversed ? 'Reversed' : 'Valid'}</td>
                  <td>
                    {!payment.isReversed && (
                      <button
                        type="button"
                        className="secondary"
                        onClick={() => {
                          setReverseFor(payment.id);
                          setReason('');
                          setReverseError(null);
                        }}
                      >
                        Reverse
                      </button>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}

        {reverseFor !== null && (
          <div className="reverse-box">
            <h4>
              Reverse receipt{' '}
              <span className="mono">
                {student.payments.find((p) => p.id === reverseFor)?.receiptNo}
              </span>
            </h4>
            <p className="muted">
              A payment is never deleted. Reversing records a correction and puts the amount back on
              the student&apos;s due. This can only be done once.
            </p>

            <ErrorMessage message={reverseError} onDismiss={() => setReverseError(null)} />

            <label>
              <span>Reason (required)</span>
              <input
                type="text"
                value={reason}
                onChange={(event) => setReason(event.target.value)}
                maxLength={500}
                placeholder="e.g. Taken from the wrong student"
              />
            </label>

            <div className="row">
              <button
                type="button"
                onClick={() => void reverse(reverseFor)}
                disabled={reverseBusy}
              >
                {reverseBusy ? 'Reversing…' : 'Confirm reversal'}
              </button>
              <button
                type="button"
                className="secondary"
                onClick={() => setReverseFor(null)}
                disabled={reverseBusy}
              >
                Cancel
              </button>
            </div>
          </div>
        )}
      </section>

      <section className="card">
        <h3>Reversals</h3>
        {student.reversals.length === 0 ? (
          <Empty message="No payment has been reversed for this student." />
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
              {student.reversals.map((reversal) => (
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

      {branches.length === 0 && (
        <p className="muted">No branches exist yet — create one on the Setup screen.</p>
      )}
    </div>
  );
}
