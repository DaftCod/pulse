import { useEffect, useMemo, useState } from 'react'
import { BarChart, Bar, XAxis, YAxis, Tooltip, ResponsiveContainer } from 'recharts'
import { createLink, getAllStats, listLinks, type LinkStats, type ShortLink } from './api'
import { useAnalyticsHub } from './useAnalyticsHub'

export default function App() {
  const [url, setUrl] = useState('')
  const [customCode, setCustomCode] = useState('')
  const [links, setLinks] = useState<ShortLink[]>([])
  const [apiStats, setApiStats] = useState<LinkStats[]>([])
  const [error, setError] = useState('')
  const [creating, setCreating] = useState(false)

  const { stats: liveStats, connected } = useAnalyticsHub()

  const mergedStats = useMemo<LinkStats[]>(() => {
    const map = new Map<string, LinkStats>(apiStats.map(s => [s.shortCode, s]))
    for (const [shortCode, live] of Object.entries(liveStats)) {
      const existing = map.get(shortCode)
      map.set(shortCode, existing
        ? { ...existing, totalClicks: live.totalClicks, lastClickedAt: live.lastClickedAt }
        : live)
    }
    return Array.from(map.values()).sort((a, b) => b.totalClicks - a.totalClicks)
  }, [apiStats, liveStats])

  useEffect(() => {
    listLinks().then(setLinks).catch(console.error)
    getAllStats().then(setApiStats).catch(console.error)
  }, [])

  async function handleCreate(e: React.FormEvent) {
    e.preventDefault()
    setError('')
    setCreating(true)
    try {
      const link = await createLink(url, customCode || undefined)
      setLinks(prev => [link, ...prev])
      setUrl('')
      setCustomCode('')
    } catch (err) {
      setError(String(err))
    } finally {
      setCreating(false)
    }
  }

  const chartData = mergedStats.slice(0, 10).map(s => ({
    name: s.shortCode,
    clicks: s.totalClicks,
  }))

  return (
    <div style={{ maxWidth: 900, margin: '0 auto', padding: '2rem 1rem' }}>
      <header style={{ marginBottom: '2rem' }}>
        <h1 style={{ margin: 0, color: '#38bdf8' }}>Pulse</h1>
        <small style={{ color: connected ? '#4ade80' : '#f87171' }}>
          {connected ? 'Live' : 'Disconnected'}
        </small>
      </header>

      <section style={{ marginBottom: '2rem' }}>
        <h2>Shorten a URL</h2>
        <form onSubmit={handleCreate} style={{ display: 'flex', gap: '0.5rem', flexWrap: 'wrap' }}>
          <input
            type="url"
            value={url}
            onChange={e => setUrl(e.target.value)}
            placeholder="https://example.com/very/long/url"
            required
            style={inputStyle}
          />
          <input
            type="text"
            value={customCode}
            onChange={e => setCustomCode(e.target.value)}
            placeholder="custom-code (optional)"
            style={{ ...inputStyle, width: 200 }}
          />
          <button type="submit" disabled={creating} style={btnStyle}>
            {creating ? 'Creating…' : 'Shorten'}
          </button>
        </form>
        {error && <p style={{ color: '#f87171' }}>{error}</p>}
      </section>

      <section style={{ marginBottom: '2rem' }}>
        <h2>Your Links</h2>
        {links.length === 0 ? (
          <p style={{ color: '#94a3b8' }}>No links yet.</p>
        ) : (
          <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: 14 }}>
            <thead>
              <tr style={{ borderBottom: '1px solid #334155' }}>
                <th style={thStyle}>Short Code</th>
                <th style={thStyle}>Original URL</th>
                <th style={thStyle}>Clicks</th>
              </tr>
            </thead>
            <tbody>
              {links.map(l => {
                const clicks = liveStats[l.shortCode]?.totalClicks ?? mergedStats.find(s => s.shortCode === l.shortCode)?.totalClicks ?? 0
                return (
                  <tr key={l.shortCode} style={{ borderBottom: '1px solid #1e293b' }}>
                    <td style={tdStyle}>
                      <a href={l.shortUrl} target="_blank" rel="noreferrer">{l.shortCode}</a>
                    </td>
                    <td style={{ ...tdStyle, maxWidth: 400, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>
                      {l.originalUrl}
                    </td>
                    <td style={tdStyle}>{clicks}</td>
                  </tr>
                )
              })}
            </tbody>
          </table>
        )}
      </section>

      <section>
        <h2>Top 10 Links by Clicks (live)</h2>
        {chartData.length === 0 ? (
          <p style={{ color: '#94a3b8' }}>No analytics yet — click a short link to see data.</p>
        ) : (
          <ResponsiveContainer width="100%" height={300}>
            <BarChart data={chartData} margin={{ top: 5, right: 20, left: 0, bottom: 5 }}>
              <XAxis dataKey="name" stroke="#94a3b8" />
              <YAxis stroke="#94a3b8" allowDecimals={false} />
              <Tooltip contentStyle={{ background: '#1e293b', border: 'none' }} />
              <Bar dataKey="clicks" fill="#38bdf8" radius={[4, 4, 0, 0]} />
            </BarChart>
          </ResponsiveContainer>
        )}
      </section>
    </div>
  )
}

const inputStyle: React.CSSProperties = {
  flex: 1,
  minWidth: 260,
  padding: '0.5rem 0.75rem',
  background: '#1e293b',
  border: '1px solid #334155',
  borderRadius: 6,
  color: '#f1f5f9',
  fontSize: 14,
}

const btnStyle: React.CSSProperties = {
  padding: '0.5rem 1.25rem',
  background: '#0ea5e9',
  color: '#fff',
  border: 'none',
  borderRadius: 6,
  cursor: 'pointer',
  fontWeight: 600,
}

const thStyle: React.CSSProperties = {
  textAlign: 'left',
  padding: '0.5rem 0.75rem',
  color: '#94a3b8',
  fontWeight: 600,
}

const tdStyle: React.CSSProperties = {
  padding: '0.5rem 0.75rem',
}
