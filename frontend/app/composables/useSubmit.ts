/** Tracks the progress and outcome of a form's request. */
export function useSubmit(action: () => Promise<void>) {
  const state = reactive({ saving: false, saved: false, error: null as ApiError | null, submit })

  async function submit() {
    Object.assign(state, { saving: true, saved: false, error: null })
    try {
      await action()
      state.saved = true
    }
    catch (cause) {
      state.error = parseApiError(cause)
    }
    finally {
      state.saving = false
    }
  }

  return state
}
