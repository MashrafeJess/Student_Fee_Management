import { NavLink, Navigate, Route, Routes } from 'react-router-dom';
import { BranchProvider, useBranches } from './components/BranchContext';
import { BranchSelector } from './components/BranchSelector';
import { ErrorBoundary } from './components/ErrorBoundary';
import { ErrorMessage } from './components/Feedback';
import { CollectionsPage } from './pages/CollectionsPage';
import { DuesPage } from './pages/DuesPage';
import { EnrollPage } from './pages/EnrollPage';
import { SetupPage } from './pages/SetupPage';
import { StudentDetailsPage } from './pages/StudentDetailsPage';
import { StudentsPage } from './pages/StudentsPage';

function Shell() {
  const { error, reload } = useBranches();

  return (
    <>
      <header className="app-header">
        <div className="brand">
          <strong>Student Fee &amp; Due Ledger</strong>
        </div>
        <BranchSelector />
      </header>

      <nav className="app-nav">
        <NavLink to="/setup">Setup</NavLink>
        <NavLink to="/enroll">Enrol</NavLink>
        <NavLink to="/students">Students</NavLink>
        <NavLink to="/collections">Daily collection</NavLink>
        <NavLink to="/dues">Branch dues</NavLink>
      </nav>

      <main className="app-main">
        {error && (
          <div className="stack">
            <ErrorMessage message={error} />
            <div>
              <button type="button" onClick={() => void reload()}>
                Try again
              </button>
            </div>
          </div>
        )}

        <ErrorBoundary>
          <Routes>
            <Route path="/" element={<Navigate to="/students" replace />} />
            <Route path="/setup" element={<SetupPage />} />
            <Route path="/enroll" element={<EnrollPage />} />
            <Route path="/students" element={<StudentsPage />} />
            <Route path="/students/:studentId" element={<StudentDetailsPage />} />
            <Route path="/collections" element={<CollectionsPage />} />
            <Route path="/dues" element={<DuesPage />} />
            <Route
              path="*"
              element={
                <section className="card">
                  <h2>Page not found</h2>
                  <p className="muted">That screen does not exist. Use the menu above.</p>
                </section>
              }
            />
          </Routes>
        </ErrorBoundary>
      </main>
    </>
  );
}

export default function App() {
  return (
    <BranchProvider>
      <Shell />
    </BranchProvider>
  );
}
