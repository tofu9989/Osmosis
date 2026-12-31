/** Only allows same-site paths, so a crafted login link cannot send users elsewhere. */
export function safeRedirect(target: unknown): string {
  return typeof target === 'string' && /^\/(?![/\\])/.test(target) ? target : '/'
}
