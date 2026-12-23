/** Lets promise callbacks and timers that are already due run (e.g. after an HTTP flush). */
export function settle(): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, 0));
}
