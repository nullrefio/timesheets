// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ApiError, UNAUTHORIZED_EVENT, fetchMe, login, setTokenSource } from './api'

function respond(status: number, body: unknown = {}) {
  return vi.fn().mockResolvedValue(
    new Response(JSON.stringify(body), {
      status,
      headers: { 'Content-Type': 'application/json' },
    }),
  )
}

describe('api client', () => {
  afterEach(() => {
    vi.unstubAllGlobals()
    setTokenSource(() => null)
  })

  function listen() {
    const handler = vi.fn()
    window.addEventListener(UNAUTHORIZED_EVENT, handler)
    return { handler, stop: () => window.removeEventListener(UNAUTHORIZED_EVENT, handler) }
  }

  it('sends the bearer token and raises one unauthorized event on 401', async () => {
    vi.stubGlobal('fetch', respond(401, { title: 'Unauthorized' }))
    setTokenSource(() => 'abc')
    const { handler, stop } = listen()
    await expect(fetchMe()).rejects.toMatchObject({ status: 401 })
    expect(handler).toHaveBeenCalledTimes(1)
    const headers = (fetch as ReturnType<typeof vi.fn>).mock.calls[0][1].headers as Headers
    expect(headers.get('Authorization')).toBe('Bearer abc')
    stop()
  })

  it('does not sign out on 403: the role simply may not do that', async () => {
    vi.stubGlobal('fetch', respond(403, { detail: 'Not allowed' }))
    setTokenSource(() => 'abc')
    const { handler, stop } = listen()
    await expect(fetchMe()).rejects.toThrow('Not allowed')
    expect(handler).not.toHaveBeenCalled()
    stop()
  })

  it('never shows a .NET exception’s default text: the first field message is used instead', async () => {
    vi.stubGlobal(
      'fetch',
      respond(422, {
        title: 'The request was rejected',
        detail:
          "Exception of type 'Nullref.Common.ModelBases.Exceptions.RequestValidationException' was thrown.",
        errors: { FullName: ['The name does not match the name on your profile.'] },
      }),
    )
    await expect(fetchMe()).rejects.toThrow('The name does not match the name on your profile.')
  })

  it('does not treat a wrong password as an expired session', async () => {
    vi.stubGlobal('fetch', respond(401, { detail: 'Email or password is wrong.' }))
    setTokenSource(() => null)
    const { handler, stop } = listen()
    await expect(login({ email: 'a@b.c', password: 'x' })).rejects.toThrow(
      'Email or password is wrong.',
    )
    expect(handler).not.toHaveBeenCalled()
    stop()
  })

  it('keeps the server message and status on the error', async () => {
    vi.stubGlobal('fetch', respond(404, { detail: 'No such thing' }))
    const error = await fetchMe().catch((e: unknown) => e)
    expect(error).toBeInstanceOf(ApiError)
    expect((error as ApiError).status).toBe(404)
    expect((error as ApiError).message).toBe('No such thing')
  })
})
