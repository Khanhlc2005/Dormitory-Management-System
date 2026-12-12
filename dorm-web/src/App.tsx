import React from 'react';
import { Navigate, Route, Routes } from 'react-router-dom';
import { useAuth } from './auth/AuthContext';
import {
  AUDIT_ROLES,
  DASHBOARD_ROLES,
  REPAIR_ROLES,
  ROLE_HOME_ROUTE,
  ROLES,
} from './auth/roles';
import { RoleGuard } from './auth/RoleGuard';
import { MainLayout } from './layouts/MainLayout';
import { AuditLogPage } from './features/service/AuditLogPage';
import { DashboardPage } from './features/service/DashboardPage';
import { RepairsPage } from './features/service/RepairsPage';
import { ForbiddenPage } from './pages/ForbiddenPage';
import { LoginPage } from './pages/LoginPage';
import { PlaceholderPage } from './pages/PlaceholderPage';

const HomeRedirect: React.FC = () => {
  const { isAuthenticated, user } = useAuth();
  if (!isAuthenticated || !user) return <Navigate to="/login" replace />;
  return <Navigate to={ROLE_HOME_ROUTE[user.role]} replace />;
};

export const App: React.FC = () => (
  <Routes>
    <Route path="/login" element={<LoginPage />} />
    <Route path="/register" element={<LoginPage />} />
    <Route path="/403" element={<ForbiddenPage />} />
    <Route path="/" element={<HomeRedirect />} />

    <Route
      element={
        <RoleGuard>
          <MainLayout />
        </RoleGuard>
      }
    >
      {/* Module Service & Insight (M3 - Khanh Vu) */}
      <Route
        path="/dashboard"
        element={
          <RoleGuard allowedRoles={DASHBOARD_ROLES}>
            <DashboardPage />
          </RoleGuard>
        }
      />
      <Route
        path="/repairs"
        element={
          <RoleGuard allowedRoles={REPAIR_ROLES}>
            <RepairsPage />
          </RoleGuard>
        }
      />
      <Route
        path="/audit-logs"
        element={
          <RoleGuard allowedRoles={AUDIT_ROLES}>
            <AuditLogPage />
          </RoleGuard>
        }
      />

      {/* Module Housing (M1 - Khanh Bui) */}
      <Route
        path="/buildings"
        element={
          <RoleGuard allowedRoles={[ROLES.DormitoryAdmin, ROLES.Manager, ROLES.FinanceOfficer, ROLES.MaintenanceStaff]}>
            <PlaceholderPage
              eyebrow="HOUSING"
              title="Buildings & rooms"
              subtitle="Quản lý tòa nhà, phòng và sức chứa giường."
              owner="M1 · Housing"
            />
          </RoleGuard>
        }
      />
      <Route
        path="/residents"
        element={
          <RoleGuard allowedRoles={[ROLES.DormitoryAdmin, ROLES.Manager, ROLES.FinanceOfficer]}>
            <PlaceholderPage
              eyebrow="HOUSING"
              title="Residents & contracts"
              subtitle="Duyệt hồ sơ cư dân và quản lý hợp đồng thuê giường."
              owner="M1 · Housing"
            />
          </RoleGuard>
        }
      />

      {/* Module Billing (M2 - Tien) */}
      <Route
        path="/readings"
        element={
          <RoleGuard allowedRoles={[ROLES.DormitoryAdmin, ROLES.Manager, ROLES.FinanceOfficer, ROLES.MaintenanceStaff]}>
            <PlaceholderPage
              eyebrow="BILLING"
              title="Readings & tariffs"
              subtitle="Ghi chỉ số điện nước, bảng giá và Import/Export XML."
              owner="M2 · Billing"
            />
          </RoleGuard>
        }
      />
      <Route
        path="/invoices"
        element={
          <RoleGuard allowedRoles={[ROLES.DormitoryAdmin, ROLES.Manager, ROLES.FinanceOfficer]}>
            <PlaceholderPage
              eyebrow="BILLING"
              title="Invoices & payments"
              subtitle="Sinh hóa đơn hàng tháng và ghi nhận thanh toán."
              owner="M2 · Billing"
            />
          </RoleGuard>
        }
      />
      <Route
        path="/my-dorm"
        element={
          <RoleGuard allowedRoles={[ROLES.Resident]}>
            <PlaceholderPage
              eyebrow="MY ACCOUNT"
              title="My dorm"
              subtitle="Thông tin giường ở, hợp đồng, hóa đơn và yêu cầu của tôi."
              owner="M2 · Billing"
            />
          </RoleGuard>
        }
      />
    </Route>

    <Route path="*" element={<HomeRedirect />} />
  </Routes>
);

export default App;
