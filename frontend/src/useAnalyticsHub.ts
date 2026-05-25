import { useEffect, useRef, useState } from 'react'
import * as signalR from '@microsoft/signalr'
import type { LinkStats } from './api'

export function useAnalyticsHub() {
  const connectionRef = useRef<signalR.HubConnection | null>(null)
  const [stats, setStats] = useState<Record<string, LinkStats>>({})
  const [connected, setConnected] = useState(false)

  useEffect(() => {
    const connection = new signalR.HubConnectionBuilder()
      .withUrl('/hubs/analytics')
      .withAutomaticReconnect()
      .build()

    connection.on('StatsUpdated', (update: { shortCode: string; originalUrl: string; totalClicks: number; lastClickedAt: string }) => {
      setStats(prev => ({
        ...prev,
        [update.shortCode]: {
          shortCode: update.shortCode,
          originalUrl: update.originalUrl || prev[update.shortCode]?.originalUrl ?? '',
          totalClicks: update.totalClicks,
          lastClickedAt: update.lastClickedAt,
        },
      }))
    })

    connection.onclose(() => setConnected(false))
    connection.onreconnected(() => setConnected(true))

    connection.start()
      .then(() => setConnected(true))
      .catch(console.error)

    connectionRef.current = connection
    return () => { connection.stop() }
  }, [])

  return { stats, connected }
}
