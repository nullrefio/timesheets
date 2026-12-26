import { fireEvent, render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import Demo from '../pages/Demo'
import { DEMO_VIDEO_URL } from './DemoVideo'

describe('DemoVideo', () => {
  beforeEach(() => {
    // jsdom does not implement media playback.
    vi.spyOn(HTMLMediaElement.prototype, 'play').mockImplementation(() => Promise.resolve())
  })
  afterEach(() => vi.restoreAllMocks())

  function mount() {
    render(
      <MemoryRouter>
        <Demo />
      </MemoryRouter>,
    )
    return screen.getByLabelText('Timesheets narrated walkthrough')
  }

  it('points at the production file so it also plays from a local server', () => {
    expect(DEMO_VIDEO_URL).toBe('https://timesheets.cc/demo/demo.mp4')
  })

  it('has no source and downloads nothing until play is pressed', () => {
    const video = mount()
    expect(video).toHaveAttribute('preload', 'none')
    expect(video).not.toHaveAttribute('src')
  })

  it('sets the source and shows a loader when play is pressed, then the controls once it plays', () => {
    const video = mount()
    fireEvent.click(screen.getByRole('button', { name: /Watch the demo/ }))
    expect(video).toHaveAttribute('src', DEMO_VIDEO_URL)
    expect(screen.getByRole('status')).toHaveTextContent('Loading the video')
    fireEvent.playing(video)
    expect(screen.queryByRole('status')).toBeNull()
    expect(video).toHaveAttribute('controls')
  })

  it('offers a retry and a download when the file cannot be loaded', () => {
    const video = mount()
    fireEvent.click(screen.getByRole('button', { name: /Watch the demo/ }))
    fireEvent.error(video)
    expect(screen.getByRole('alert')).toHaveTextContent('The video could not be loaded.')
    expect(screen.getByRole('button', { name: 'Try again' })).toBeVisible()
    expect(screen.getByRole('link', { name: 'Download it' })).toHaveAttribute(
      'href',
      DEMO_VIDEO_URL,
    )
  })
})
