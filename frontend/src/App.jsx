import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { AuthProvider } from './context/AuthContext';
import { PortalGateway } from './components/PortalGateway';
import { PortalLogin } from './components/PortalLogin';
import { PortalRoute } from './components/PortalRoute';
import { StaffLayout } from './portals/staff/StaffLayout';
import { StaffDashboardPage } from './portals/staff/StaffDashboardPage';
import { UsersPage } from './portals/staff/UsersPage';
import { SubjectsPage } from './portals/staff/SubjectsPage';
import { QuestionsPage } from './portals/staff/QuestionsPage';
import { ExaminationsPage } from './portals/staff/ExaminationsPage';
import { MonitoringResultsPage } from './portals/staff/MonitoringResultsPage';
import { StudentLayout } from './portals/student/StudentLayout';
import { StudentExamsPage } from './portals/student/StudentExamsPage';
import { ExamRunnerPage } from './portals/student/ExamRunnerPage';
import { StudentResultsPage } from './portals/student/StudentResultsPage';

export default function App() {
  return (
    <AuthProvider>
      <BrowserRouter>
        <Routes>
          <Route path="/" element={<PortalGateway />} />
          <Route path="/staff/login" element={<PortalLogin portal="staff" />} />
          <Route path="/student/login" element={<PortalLogin portal="student" />} />

          {/* Portal 1: Staff / Management Portal */}
          <Route
            path="/staff"
            element={
              <PortalRoute allowedRoles={['Administrator', 'Examiner']} redirectTo="/staff/login">
                <StaffLayout />
              </PortalRoute>
            }
          >
            <Route index element={<Navigate to="/staff/dashboard" replace />} />
            <Route path="dashboard" element={<StaffDashboardPage />} />
            <Route
              path="users"
              element={
                <PortalRoute allowedRoles={['Administrator']} redirectTo="/staff/dashboard">
                  <UsersPage />
                </PortalRoute>
              }
            />
            <Route path="subjects" element={<SubjectsPage />} />
            <Route path="questions" element={<QuestionsPage />} />
            <Route path="examinations" element={<ExaminationsPage />} />
            <Route path="monitoring" element={<MonitoringResultsPage />} />
          </Route>

          {/* Portal 2: Applicant / Student Portal */}
          <Route
            path="/student"
            element={
              <PortalRoute allowedRoles={['Student']} redirectTo="/student/login">
                <StudentLayout />
              </PortalRoute>
            }
          >
            <Route index element={<Navigate to="/student/exams" replace />} />
            <Route path="exams" element={<StudentExamsPage />} />
            <Route path="results" element={<StudentResultsPage />} />
          </Route>

          <Route
            path="/student/exam/:examinationId"
            element={
              <PortalRoute allowedRoles={['Student']} redirectTo="/student/login">
                <ExamRunnerPage />
              </PortalRoute>
            }
          />

          <Route path="*" element={<Navigate to="/" replace />} />
        </Routes>
      </BrowserRouter>
    </AuthProvider>
  );
}
