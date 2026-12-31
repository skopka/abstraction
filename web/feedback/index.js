import { useEffect, useRef } from 'react';
import { createFeedback } from './feedback.js';
export { createFeedback, guardForm, trackNavigation } from './feedback.js';
/** Attach the returned ref to a host. The presenter is available after the effect runs. */
export function useFeedback(options) {
  const ref = useRef(null);
  const presenter = useRef(null);
  useEffect(() => {
    const instance = createFeedback(ref.current, options);
    presenter.current = instance;
    return () => {
      instance.dispose();
      presenter.current = null;
    };
  }, []);
  return [ref, presenter];
}
