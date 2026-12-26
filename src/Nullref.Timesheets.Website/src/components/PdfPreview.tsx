import { useEffect, useState } from 'react'

/** Shows a PDF blob in a frame. The object URL is created for the blob and revoked when it changes or unmounts. */
export function PdfPreview({ blob, title }: { blob: Blob; title: string }) {
  const [url, setUrl] = useState<string | null>(null)
  useEffect(() => {
    const next = URL.createObjectURL(blob)
    setUrl(next)
    return () => URL.revokeObjectURL(next)
  }, [blob])
  if (!url) return null
  return <iframe className="pdf-frame" title={title} src={url} />
}
