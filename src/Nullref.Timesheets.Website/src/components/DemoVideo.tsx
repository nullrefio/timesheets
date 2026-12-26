import { useRef, useState } from 'react'

/**
 * Hard-coded production URL (not relative) so the video also plays from a local dev server.
 * Uploaded by `copy-demo-video.bat` to `~/timesheets/dist/demo/demo.mp4` on the server.
 */
export const DEMO_VIDEO_URL = 'https://timesheets.cc/demo/demo.mp4'

type Phase = 'idle' | 'loading' | 'playing' | 'failed'

/**
 * The narrated walkthrough. Nothing is downloaded until the visitor presses play: the `<video>` has `preload="none"` and no
 * `src` until the click. After the click a loader covers the player until the first frames are playing, and again if
 * playback stalls to buffer.
 */
export function DemoVideo() {
  const player = useRef<HTMLVideoElement>(null)
  const [phase, setPhase] = useState<Phase>('idle')

  function start() {
    const video = player.current
    if (!video) return
    setPhase('loading')
    // Setting src inside the click is what starts the download; before this the element has no source.
    if (!video.getAttribute('src')) video.src = DEMO_VIDEO_URL
    video.play().catch((error: unknown) => {
      // A pending play() that is interrupted (pause, seek) is not a failure; anything else is.
      if (error instanceof DOMException && error.name === 'AbortError') return
      setPhase('failed')
    })
  }

  function retry() {
    const video = player.current
    if (video) {
      video.removeAttribute('src')
      video.load()
    }
    start()
  }

  return (
    <div className="demo-video" data-phase={phase}>
      {/* Captions are burned into the picture by the render, so there is no separate text track. */}
      {/* eslint-disable-next-line jsx-a11y/media-has-caption */}
      <video
        ref={player}
        className="demo-video-player"
        controls={phase === 'playing'}
        preload="none"
        playsInline
        aria-label="Timesheets narrated walkthrough"
        onPlaying={() => setPhase('playing')}
        onWaiting={() => setPhase((current) => (current === 'playing' ? 'loading' : current))}
        onError={() => setPhase('failed')}
      >
        Your browser cannot play this video. <a href={DEMO_VIDEO_URL}>Download the demo video</a>.
      </video>

      {phase === 'idle' ? (
        <button type="button" className="demo-video-card" onClick={start}>
          <span className="demo-video-play" aria-hidden="true">
            <svg viewBox="0 0 24 24" width="34" height="34">
              <path d="M8 5.5v13l11-6.5z" fill="currentColor" />
            </svg>
          </span>
          <span className="demo-video-label">
            Watch the demo <small>Narrated walkthrough, about 2 minutes</small>
          </span>
        </button>
      ) : null}

      {phase === 'loading' ? (
        <div className="demo-video-loader" role="status" aria-live="polite">
          <span className="demo-video-spinner" aria-hidden="true" />
          <span>Loading the video&hellip;</span>
        </div>
      ) : null}

      {phase === 'failed' ? (
        <div className="demo-video-loader" role="alert">
          <span>The video could not be loaded.</span>
          <div className="row">
            <button type="button" className="btn btn-primary btn-sm" onClick={retry}>
              Try again
            </button>
            <a className="btn btn-sm btn-link" href={DEMO_VIDEO_URL}>
              Download it
            </a>
          </div>
        </div>
      ) : null}
    </div>
  )
}
