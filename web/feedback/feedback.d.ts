export type FeedbackStatus = 'success' | 'information' | 'warning' | 'error';
export interface FeedbackOptions {
  duration?: number;
  maxVisible?: number;
  maxQueued?: number;
  dismissLabel?: string;
  retryLabel?: string;
  workingLabel?: string;
  failureLabel?: string;
  elapsedLabel?: (seconds: number) => string;
  position?: 'bottom-end' | 'bottom-start' | 'top-end' | 'top-start' | 'inline';
}
export interface Presenter {
  show(text: string, status?: FeedbackStatus, retry?: () => void): void;
  busy(active: boolean, text?: string, progress?: number | null): void;
  run<T>(
    key: string,
    operation: () => T | Promise<T>,
    options?: {
      loading?: string;
      success?: string;
      failure?: string;
      retry?: boolean;
    },
  ): Promise<T>;
  dispose(): void;
}
export function createFeedback(host: HTMLElement, options?: FeedbackOptions): Presenter;
export function trackNavigation(presenter: Presenter, label?: string): () => void;
export function guardForm(
  form: HTMLFormElement,
  options?: {
    presenter?: Presenter;
    loading?: string;
    confirm?: () => boolean;
  },
): { reset(): void; dispose(): void };
