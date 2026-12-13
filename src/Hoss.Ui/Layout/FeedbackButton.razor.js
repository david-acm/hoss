// What only the browser knows, sent with a player's feedback: the viewport and the user agent.
export function browserContext() {
  return { viewport: `${window.innerWidth}x${window.innerHeight}`, userAgent: navigator.userAgent };
}
