import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
} from 'react';
import { api, ApiError } from '../api/client';
import type { Branch } from '../api/types';

const STORAGE_KEY = 'student-fee.branchId';

interface BranchContextValue {
  branches: Branch[];
  branch: Branch | null;
  branchId: number | null;
  setBranchId: (id: number | null) => void;
  loading: boolean;
  error: string | null;
  reload: () => Promise<void>;
}

const BranchContext = createContext<BranchContextValue | null>(null);

export function BranchProvider({ children }: { children: ReactNode }) {
  const [branches, setBranches] = useState<Branch[]>([]);
  const [branchId, setBranchIdState] = useState<number | null>(() => {
    const stored = localStorage.getItem(STORAGE_KEY);
    return stored ? Number(stored) : null;
  });
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const reload = useCallback(async () => {
    setLoading(true);
    setError(null);

    try {
      const list = await api.getBranches();
      setBranches(list);

      // Drop a remembered branch that no longer exists, and pick the only one if there is just one.
      setBranchIdState((current) => {
        if (current && list.some((b) => b.id === current)) return current;
        return list.length === 1 ? list[0].id : null;
      });
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Could not load the list of branches.');
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    void reload();
  }, [reload]);

  const setBranchId = useCallback((id: number | null) => {
    setBranchIdState(id);
    if (id) localStorage.setItem(STORAGE_KEY, String(id));
    else localStorage.removeItem(STORAGE_KEY);
  }, []);

  const value = useMemo<BranchContextValue>(
    () => ({
      branches,
      branch: branches.find((b) => b.id === branchId) ?? null,
      branchId,
      setBranchId,
      loading,
      error,
      reload,
    }),
    [branches, branchId, setBranchId, loading, error, reload],
  );

  return <BranchContext.Provider value={value}>{children}</BranchContext.Provider>;
}

export function useBranches(): BranchContextValue {
  const context = useContext(BranchContext);
  if (!context) throw new Error('useBranches must be used inside BranchProvider');
  return context;
}
