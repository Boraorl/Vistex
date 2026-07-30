"use client";

type EmptyProps = {
  title: string;
  body?: string;
  action?: React.ReactNode;
};

export function EmptyState({ title, body, action }: EmptyProps) {
  return (
    <div className="status-panel status-panel--empty" role="status">
      <p className="status-panel__title">{title}</p>
      {body ? <p className="status-panel__body">{body}</p> : null}
      {action ? <div className="status-panel__action">{action}</div> : null}
    </div>
  );
}

type ErrorProps = {
  title?: string;
  message: string;
  onRetry?: () => void;
};

export function ErrorState({ title = "Something went wrong", message, onRetry }: ErrorProps) {
  return (
    <div className="status-panel status-panel--error" role="alert">
      <p className="status-panel__title">{title}</p>
      <p className="status-panel__body">{message}</p>
      {onRetry ? (
        <div className="status-panel__action">
          <button type="button" className="status-panel__retry" onClick={onRetry}>
            Retry
          </button>
        </div>
      ) : null}
    </div>
  );
}
