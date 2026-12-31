export interface ApiError {
  message: string
  /** First validation message per field, keyed by camelCase field name. */
  fields: Record<string, string>
}

export function getErrorStatus(error: unknown): number | undefined {
  return (error as { statusCode?: number } | null)?.statusCode
}

export function parseApiError(error: unknown): ApiError {
  const problem = (error as { data?: { title?: string, errors?: Record<string, string[]> } } | null)?.data
  const fields: Record<string, string> = {}
  for (const [key, messages] of Object.entries(problem?.errors ?? {})) {
    if (messages[0]) {
      fields[key.charAt(0).toLowerCase() + key.slice(1)] = messages[0]
    }
  }

  if (getErrorStatus(error) === 429) {
    return { message: 'Too many attempts. Please wait a minute and try again.', fields }
  }
  return { message: problem?.title ?? 'Something went wrong. Please try again.', fields }
}
