import React from 'react';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { Header } from '@/components/Header';
import { ToastContainer } from '@/components/ToastContainer';
import { ErrorBoundary } from '@/components/ErrorBoundary';
import { SetupPage } from '@/pages/SetupPage';
import { AdmissionPage } from '@/pages/AdmissionPage';
import { StudentsPage } from '@/pages/StudentsPage';
import { StudentDetailPage } from '@/pages/StudentDetailPage';
import { CollectionsPage } from '@/pages/CollectionsPage';
import { DueReportPage } from '@/pages/DueReportPage';
import { NotFoundPage } from '@/pages/NotFoundPage';

export const App: React.FC = () => (
  <ErrorBoundary>
    <BrowserRouter>
      <div className="flex min-h-screen flex-col bg-slate-50 text-slate-800">
        <Header />
        <main className="flex-1">
          <Routes>
            <Route path="/" element={<Navigate to="/students" replace />} />
            <Route path="/setup" element={<SetupPage />} />
            <Route path="/admission" element={<AdmissionPage />} />
            <Route path="/students" element={<StudentsPage />} />
            <Route path="/students/:id" element={<StudentDetailPage />} />
            <Route path="/collections" element={<CollectionsPage />} />
            <Route path="/due-report" element={<DueReportPage />} />
            <Route path="*" element={<NotFoundPage />} />
          </Routes>
        </main>
        <ToastContainer />
      </div>
    </BrowserRouter>
  </ErrorBoundary>
);

export default App;
