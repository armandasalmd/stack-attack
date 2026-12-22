import { BrowserRouter, Navigate, Route, Routes } from 'react-router'
import { AppLayout } from './AppLayout'
import { Toaster } from './components/ui/toast'
import { HomePage } from './features/lobby/HomePage'
import { RoomPage } from './features/lobby/RoomPage'
import { NotFoundPage } from './NotFoundPage'

export default function App() {
  return (
    <BrowserRouter>
      <Routes>
        {/* Until the landing page takes `/`. */}
        <Route path="/" element={<Navigate to="/play" replace />} />
        <Route element={<AppLayout />}>
          <Route path="/play" element={<HomePage />} />
          <Route path="/r/:code" element={<RoomPage />} />
        </Route>
        <Route path="*" element={<NotFoundPage />} />
      </Routes>
      <Toaster />
    </BrowserRouter>
  )
}
