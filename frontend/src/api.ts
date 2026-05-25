const BASE = import.meta.env.VITE_API_BASE ?? ''

export interface ShortLink {
  shortCode: string
  shortUrl: string
  originalUrl: string
  createdAt: string
}

export interface LinkStats {
  shortCode: string
  originalUrl: string
  totalClicks: number
  lastClickedAt: string
}

export async function createLink(originalUrl: string, customCode?: string): Promise<ShortLink> {
  const res = await fetch(`${BASE}/api/links`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ originalUrl, customCode }),
  })
  if (!res.ok) throw new Error(await res.text())
  return res.json()
}

export async function listLinks(): Promise<ShortLink[]> {
  const res = await fetch(`${BASE}/api/links`)
  if (!res.ok) throw new Error(await res.text())
  return res.json()
}

export async function getAllStats(): Promise<LinkStats[]> {
  const res = await fetch(`${BASE}/api/analytics/stats`)
  if (!res.ok) throw new Error(await res.text())
  return res.json()
}
