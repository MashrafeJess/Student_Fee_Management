import { useBranches } from './BranchContext';

/**
 * The branch every payment is taken in the name of. There is no login, so this choice is the
 * cashier identifying their counter; it is remembered between visits.
 */
export function BranchSelector() {
  const { branches, branchId, setBranchId, loading } = useBranches();

  return (
    <label className="branch-selector">
      <span>Branch</span>
      <select
        value={branchId ?? ''}
        onChange={(event) => setBranchId(event.target.value ? Number(event.target.value) : null)}
        disabled={loading || branches.length === 0}
      >
        <option value="">
          {loading ? 'Loading…' : branches.length === 0 ? 'No branches yet' : 'Select your branch'}
        </option>
        {branches.map((branch) => (
          <option key={branch.id} value={branch.id}>
            {String(branch.code).padStart(3, '0')} — {branch.name}
          </option>
        ))}
      </select>
    </label>
  );
}

export function NoBranchSelected() {
  return (
    <div className="alert alert-warning">
      Choose your branch at the top of the page before taking money.
    </div>
  );
}
