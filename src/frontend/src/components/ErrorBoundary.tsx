import { Component, type ErrorInfo, type ReactNode } from 'react';

interface State {
  error: Error | null;
}

/**
 * The brief forbids a blank page or an error that only appears in the console. Any render crash
 * is caught here and shown as something a cashier can act on.
 */
export class ErrorBoundary extends Component<{ children: ReactNode }, State> {
  state: State = { error: null };

  static getDerivedStateFromError(error: Error): State {
    return { error };
  }

  componentDidCatch(error: Error, info: ErrorInfo) {
    console.error('Unhandled UI error', error, info);
  }

  render() {
    if (this.state.error) {
      return (
        <div className="card" style={{ margin: '2rem' }}>
          <h2>Something went wrong on this screen</h2>
          <p>
            The page could not be shown. Nothing you did was saved twice — no payment or reversal
            is recorded unless you saw it confirmed.
          </p>
          <p className="muted">Details: {this.state.error.message}</p>
          <button type="button" onClick={() => window.location.reload()}>
            Reload the page
          </button>
        </div>
      );
    }

    return this.props.children;
  }
}
