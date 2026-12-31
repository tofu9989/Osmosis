export default defineNuxtRouteMiddleware(async (to) => {
  const auth = useAuthStore()
  if (!auth.ready) {
    await auth.load()
  }

  if (to.path === '/login') {
    return auth.user ? navigateTo('/') : undefined
  }
  if (!auth.user) {
    return navigateTo({
      path: '/login',
      query: to.fullPath === '/' ? {} : { redirect: to.fullPath },
    })
  }
  if (to.meta.adminOnly && !auth.isAdmin) {
    return navigateTo('/')
  }
})
