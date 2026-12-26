import { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react'
import type { ReactNode } from 'react'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useNavigate } from 'react-router-dom'
import { UNAUTHORIZED_EVENT, fetchMe, login as apiLogin, setTokenSource } from '../lib/api'
import type { CurrentUser, Permission } from '../lib/api'
import { readStored, writeStored } from '../lib/storage'

const TOKEN_KEY = 'timesheets:token'

interface AuthValue {
  /** The signed-in account, or null when signed out or still loading. */
  user: CurrentUser | null
  /** True while a stored token is being checked against /auth/me. */
  loading: boolean
  signedIn: boolean
  signIn: (email: string, password: string) => Promise<void>
  /** Adopts a token the API just issued (accepting an invitation, a reset, a sign-in link or a password change). */
  adoptToken: (accessToken: string) => Promise<void>
  signOut: () => void
  /** True when the role currently holds the permission (re-read from the server, never from the token). */
  can: (...permissions: Permission[]) => boolean
}

const AuthContext = createContext<AuthValue | null>(null)

let currentToken: string | null = null
setTokenSource(() => currentToken)

function storeToken(token: string | null) {
  currentToken = token
  writeStored(TOKEN_KEY, token)
}

/**
 * The one auth source and the one place that reacts to a 401 (standards.md §26). The account and its permissions
 * come from `/auth/me`, so a role change takes effect on the next load rather than when a token expires.
 */
export function AuthProvider({ children }: { children: ReactNode }) {
  const client = useQueryClient()
  const navigate = useNavigate()
  const [hasToken, setHasToken] = useState(() => {
    currentToken = readStored(TOKEN_KEY)
    return currentToken !== null
  })

  const me = useQuery({
    queryKey: ['me'],
    queryFn: fetchMe,
    enabled: hasToken,
    retry: false,
    staleTime: 60_000,
  })

  const signOut = useCallback(() => {
    storeToken(null)
    setHasToken(false)
    client.clear()
    navigate('/login', { replace: true })
  }, [client, navigate])

  useEffect(() => {
    const onUnauthorized = () => {
      if (currentToken !== null) signOut()
    }
    window.addEventListener(UNAUTHORIZED_EVENT, onUnauthorized)
    return () => window.removeEventListener(UNAUTHORIZED_EVENT, onUnauthorized)
  }, [signOut])

  const signIn = useCallback(
    async (email: string, password: string) => {
      const result = await apiLogin({ email, password })
      storeToken(result.accessToken)
      setHasToken(true)
      await client.invalidateQueries({ queryKey: ['me'] })
    },
    [client],
  )

  const adoptToken = useCallback(
    async (accessToken: string) => {
      storeToken(accessToken)
      setHasToken(true)
      await client.invalidateQueries({ queryKey: ['me'] })
    },
    [client],
  )

  const user = hasToken ? (me.data ?? null) : null
  const value = useMemo<AuthValue>(
    () => ({
      user,
      loading: hasToken && me.isPending,
      signedIn: hasToken,
      signIn,
      adoptToken,
      signOut,
      can: (...permissions) => !!user && permissions.some((p) => user.permissions.includes(p)),
    }),
    [user, hasToken, me.isPending, signIn, adoptToken, signOut],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

// eslint-disable-next-line react-refresh/only-export-components
export function useAuth(): AuthValue {
  const value = useContext(AuthContext)
  if (!value) throw new Error('useAuth needs an AuthProvider')
  return value
}
