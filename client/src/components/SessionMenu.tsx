import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'

/**
 * Topbar session control. Anonymous visitors see a "Demo" badge (and, if the server has an
 * owner password configured, an owner-login form). The owner sees an admin menu with a
 * content-reload button and logout.
 */
export default function SessionMenu() {
  const qc = useQueryClient()
  const { data: auth } = useQuery({ queryKey: ['auth'], queryFn: api.me })
  const [open, setOpen] = useState(false)
  const [password, setPassword] = useState('')
  const [reloadMsg, setReloadMsg] = useState<string | null>(null)

  const invalidateAll = () => {
    qc.invalidateQueries({ queryKey: ['auth'] })
    qc.invalidateQueries({ queryKey: ['curriculum'] })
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
      setReloadMsg(null)
      invalidateAll()
    },
  })

  const reload = useMutation({
    mutationFn: api.reloadContent,
    onSuccess: (r) => {
      setReloadMsg(`Reloaded ${r.lessons} lessons · ${r.questions} questions`)
      qc.invalidateQueries({ queryKey: ['curriculum'] })
    },
    onError: (e) => setReloadMsg(String(e instanceof Error ? e.message : e)),
  })

  if (!auth) return null

  if (auth.isOwner) {
    return (
      <div className="session">
        <span className="badge badge-owner" title="You are signed in as the site owner">Owner</span>
        <button className="linkbtn" onClick={() => reload.mutate()} disabled={reload.isPending}>
          {reload.isPending ? 'Reloading…' : 'Reload content'}
        </button>
        <button className="linkbtn" onClick={() => logout.mutate()}>Log out</button>
        {reloadMsg && <span className="muted session-msg">{reloadMsg}</span>}
      </div>
    )
  }

  return (
    <div className="session">
      <span className="badge" title="Public demo — AI usage is capped per day">Demo</span>
      {auth.ownerLoginAvailable && (
        <div className="owner-login">
          <button className="linkbtn" onClick={() => setOpen((o) => !o)}>Owner</button>
          {open && (
            <form
              className="owner-form"
              onSubmit={(e) => {
                e.preventDefault()
                if (password) login.mutate()
              }}
            >
              <input
                type="password"
                placeholder="Owner password"
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                autoFocus
              />
              <button type="submit" disabled={login.isPending || !password}>
                {login.isPending ? '…' : 'Sign in'}
              </button>
              {login.isError && (
                <span className="error owner-error">
                  {login.error instanceof Error ? login.error.message : 'Login failed'}
                </span>
              )}
            </form>
          )}
        </div>
      )}
    </div>
  )
}
