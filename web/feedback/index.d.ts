import type { RefObject } from 'react';
import type { FeedbackOptions, Presenter } from './feedback.js';
export * from './feedback.js';
export function useFeedback<T extends HTMLElement = HTMLDivElement>(
  options?: FeedbackOptions,
): [RefObject<T | null>, RefObject<Presenter | null>];
