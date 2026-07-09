import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'

/** Session controls for anonymous demo visitors and the single site owner. */
export default function SessionMenu() {
  const queryClient = useQueryClient()
  const { data: auth } = useQuery({ queryKey: ['auth'], queryFn: api.me })
  const [open, setOpen] = useState(false)
  const [password, setPassword] = useState('')
  const [reloadMessage, setReloadMessage] = useState<string | null>(null)

  const invalidateAll = () => {
    queryClient.invalidateQueries({ queryKey: ['auth'] })
    queryClient.invalidateQueries({ queryKey: ['curriculum'] })
  }

  const login = useMutation({
    mutationFn: () => api.ownerLogin(password),
    onSuccess: () => {
      setPassword('')
      setOpen(false)
      invalidateAll()
    },
  })

  const logout = useMutation({
    mutationFn: api.logout,
    onSuccess: () => {
      setReloadMessage(null)
      invalidateAll()
    },
  })

  const reload = useMutation({
    mutationFn: api.reloadContent,
    onSuccess: (result) => {
      setReloadMessage(`Reloaded ${result.lessons} lessons · ${result.questions} questions`)
      queryClient.invalidateQueries({ queryKey: ['curriculum'] })
    },
    onError: (caught) => setReloadMessage(String(caught instanceof Error ? caught.message : caught)),
  })

  if (!auth) return null

  if (auth.isOwner) {
    return (
      <div className="session owner-session">
        <span className="badge badge-owner" title="You are signed in as the site owner"><i /> Owner</span>
        <button className="linkbtn" onClick={() => reload.mutate()} disabled={reload.isPending}>
          {reload.isPending ? 'Reloading…' : 'Reload content'}
        </button>
        <button className="linkbtn" onClick={() => logout.mutate()}>Log out</button>
        {reloadMessage && <span className="session-message">{reloadMessage}</span>}
      </div>
    )
  }

  return (
    <div className="session">
      <span className="badge" title="Public demo — AI usage is capped per day"><i /> Demo</span>
      {auth.ownerLoginAvailable && (
        <div className="owner-login">
          <button className="linkbtn" onClick={() => setOpen((current) => !current)} aria-expanded={open}>Owner</button>
          {open && (
            <form
              className="owner-form"
              onSubmit={(event) => {
                event.preventDefault()
                if (password) login.mutate()
              }}
            >
              <label htmlFor="owner-password">Owner access</label>
              <input
                id="owner-password"
                type="password"
                placeholder="Password"
                value={password}
                onChange={(event) => setPassword(event.target.value)}
                autoFocus
              />
              <button type="submit" disabled={login.isPending || !password}>{login.isPending ? '…' : 'Sign in'}</button>
              {login.isError && <span className="error owner-error">{login.error instanceof Error ? login.error.message : 'Login failed'}</span>}
            </form>
          )}
        </div>
      )}
    </div>
  )
}
