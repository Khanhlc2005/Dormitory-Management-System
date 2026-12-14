import React, { useMemo, useState } from 'react';
import {
  ApartmentOutlined,
  AuditOutlined,
  DashboardOutlined,
  FileTextOutlined,
  HistoryOutlined,
  HomeOutlined,
  LogoutOutlined,
  MenuFoldOutlined,
  MenuUnfoldOutlined,
  TeamOutlined,
  ThunderboltOutlined,
  ToolOutlined,
} from '@ant-design/icons';
import { useQuery } from '@tanstack/react-query';
import { Avatar, Badge, Button, Layout, Menu, Tooltip } from 'antd';
import type { MenuProps } from 'antd';
import { Outlet, useLocation, useNavigate } from 'react-router-dom';
import { apiClient } from '../api/client';
import type { PagedResult, UserRole } from '../api/types';
import { useAuth } from '../auth/AuthContext';
import { ROLE_LABELS, ROLES } from '../auth/roles';

const { Sider, Content } = Layout;

interface NavItemDef {
  key: string;
  label: string;
  icon: React.ReactNode;
  badgeCount?: number;
}

interface NavSectionDef {
  group: string;
  items: NavItemDef[];
}

function getInitials(fullName: string): string {
  const parts = fullName.trim().split(/\s+/).filter(Boolean);
  if (parts.length === 0) return 'U';
  if (parts.length === 1) return parts[0].slice(0, 2).toUpperCase();
  return (parts[0][0] + parts[parts.length - 1][0]).toUpperCase();
}

export const MainLayout: React.FC = () => {
  const { user, logout } = useAuth();
  const location = useLocation();
  const navigate = useNavigate();
  const [collapsed, setCollapsed] = useState(false);

  const canQuerySummary =
    user?.role === ROLES.DormitoryAdmin || user?.role === ROLES.Manager;
  const isStaff = user?.role === ROLES.MaintenanceStaff;

  const { data: openRepairsCount = 0 } = useQuery<number>({
    queryKey: ['sidebar-open-repairs', user?.role, user?.id],
    enabled: Boolean(user && (canQuerySummary || isStaff)),
    staleTime: 30_000,
    queryFn: async () => {
      if (canQuerySummary) {
        const { data } = await apiClient.get<{ repairs?: { openRepairs?: number } }>(
          '/api/dashboard/summary',
        );
        return data.repairs?.openRepairs ?? 0;
      }
      const { data } = await apiClient.get<PagedResult<unknown>>('/api/repairs', {
        params: { openOnly: true, page: 1, pageSize: 1 },
      });
      return data.totalCount ?? 0;
    },
  });

  const sections = useMemo<NavSectionDef[]>(() => {
    if (!user) return [];
    const role: UserRole = user.role;

    const itemsByKey: Record<string, NavItemDef> = {
      '/dashboard': { key: '/dashboard', label: 'Dashboard', icon: <DashboardOutlined /> },
      '/buildings': { key: '/buildings', label: 'Buildings & rooms', icon: <ApartmentOutlined /> },
      '/residents': {
        key: '/residents',
        label: role === ROLES.Resident ? 'My profile' : 'Residents & contracts',
        icon: <TeamOutlined />,
      },
      '/readings': { key: '/readings', label: 'Readings & tariffs', icon: <ThunderboltOutlined /> },
      '/invoices': { key: '/invoices', label: 'Invoices & payments', icon: <FileTextOutlined /> },
      '/repairs': {
        key: '/repairs',
        label: 'Repair requests',
        icon: <ToolOutlined />,
        badgeCount: canQuerySummary || isStaff ? openRepairsCount : undefined,
      },
      '/my-dorm': { key: '/my-dorm', label: 'My dorm', icon: <HomeOutlined /> },
      '/audit-logs': { key: '/audit-logs', label: 'Audit log', icon: <HistoryOutlined /> },
    };

    const pick = (keys: string[]) => keys.map((k) => itemsByKey[k]);

    switch (role) {
      case ROLES.DormitoryAdmin:
        return [
          { group: 'OVERVIEW', items: pick(['/dashboard']) },
          { group: 'HOUSING', items: pick(['/buildings', '/residents']) },
          { group: 'OPERATIONS', items: pick(['/readings', '/repairs']) },
          { group: 'RECORDS', items: pick(['/audit-logs']) },
        ];
      case ROLES.Manager:
        return [
          { group: 'OVERVIEW', items: pick(['/dashboard']) },
          { group: 'HOUSING', items: pick(['/buildings', '/residents']) },
          { group: 'OPERATIONS', items: pick(['/readings', '/invoices', '/repairs']) },
          { group: 'RECORDS', items: pick(['/audit-logs']) },
        ];
      case ROLES.FinanceOfficer:
        return [
          { group: 'BILLING', items: pick(['/invoices', '/readings']) },
          { group: 'HOUSING', items: pick(['/buildings', '/residents']) },
          { group: 'OVERVIEW', items: pick(['/dashboard']) },
        ];
      case ROLES.MaintenanceStaff:
        return [
          { group: 'MY WORK', items: pick(['/repairs', '/readings']) },
          { group: 'HOUSING', items: pick(['/buildings']) },
          { group: 'OVERVIEW', items: pick(['/dashboard']) },
        ];
      case ROLES.Resident:
        return [{ group: 'MY ACCOUNT', items: pick(['/my-dorm', '/residents', '/repairs']) }];
      default:
        return [];
    }
  }, [user, canQuerySummary, isStaff, openRepairsCount]);

  const menuItems: MenuProps['items'] = useMemo(
    () =>
      sections.map((section) => ({
        type: 'group' as const,
        label: collapsed ? null : (
          <span style={{ fontSize: 11, fontWeight: 600, letterSpacing: '0.05em', color: '#64748B' }}>
            {section.group}
          </span>
        ),
        children: section.items.map((item) => ({
          key: item.key,
          icon: item.icon,
          label: (
            <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 8 }}>
              <span>{item.label}</span>
              {!collapsed && item.badgeCount !== undefined && item.badgeCount > 0 && (
                <Badge
                  count={`${item.badgeCount} open`}
                  style={{
                    backgroundColor: '#DBEAFE',
                    color: '#1D4ED8',
                    fontSize: 11,
                    fontWeight: 600,
                    boxShadow: 'none',
                  }}
                />
              )}
            </div>
          ),
        })),
      })),
    [sections, collapsed],
  );

  const handleLogout = () => {
    logout();
    navigate('/login', { replace: true });
  };

  return (
    <Layout style={{ minHeight: '100vh', background: '#F8FAFC' }}>
      <Sider
        collapsible
        collapsed={collapsed}
        trigger={null}
        width={256}
        collapsedWidth={72}
        style={{
          background: '#F1F5F9',
          borderRight: '1px solid #E2E8F0',
          position: 'sticky',
          top: 0,
          height: '100vh',
          display: 'flex',
          flexDirection: 'column',
        }}
      >
        <div
          style={{
            display: 'flex',
            flexDirection: 'column',
            height: '100%',
          }}
        >
          {/* Brand Header */}
          <div
            style={{
              height: 64,
              padding: collapsed ? '0 12px' : '0 16px',
              display: 'flex',
              alignItems: 'center',
              justifyContent: collapsed ? 'center' : 'space-between',
              borderBottom: '1px solid #E2E8F0',
            }}
          >
            <div style={{ display: 'flex', alignItems: 'center', gap: 10, overflow: 'hidden' }}>
              <div
                style={{
                  width: 34,
                  height: 34,
                  borderRadius: 8,
                  background: '#2563EB',
                  color: '#FFFFFF',
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'center',
                  flexShrink: 0,
                  fontSize: 16,
                }}
              >
                <AuditOutlined />
              </div>
              {!collapsed && (
                <div style={{ lineHeight: 1.2, overflow: 'hidden' }}>
                  <div style={{ fontWeight: 700, fontSize: 14, color: '#0F172A', whiteSpace: 'nowrap' }}>
                    SSI Dormitory
                  </div>
                  <div style={{ fontSize: 11, color: '#64748B', whiteSpace: 'nowrap' }}>
                    Operations
                  </div>
                </div>
              )}
            </div>
            {!collapsed && (
              <Tooltip title="Collapse sidebar">
                <Button
                  type="text"
                  size="small"
                  icon={<MenuFoldOutlined />}
                  onClick={() => setCollapsed(true)}
                />
              </Tooltip>
            )}
          </div>

          {collapsed && (
            <div style={{ padding: '8px 0', textAlign: 'center' }}>
              <Tooltip title="Expand sidebar">
                <Button
                  type="text"
                  size="small"
                  icon={<MenuUnfoldOutlined />}
                  onClick={() => setCollapsed(false)}
                />
              </Tooltip>
            </div>
          )}

          {/* Menu */}
          <div style={{ flex: 1, overflowY: 'auto', padding: '8px 6px' }}>
            <Menu
              mode="inline"
              selectedKeys={[location.pathname]}
              items={menuItems}
              onClick={({ key }) => navigate(key)}
              style={{
                background: 'transparent',
                borderInlineEnd: 'none',
              }}
            />
          </div>

          {/* User Footer */}
          {user && (
            <div
              style={{
                padding: collapsed ? '12px 8px' : '12px 14px',
                borderTop: '1px solid #E2E8F0',
                background: '#F1F5F9',
              }}
            >
              <div
                style={{
                  display: 'flex',
                  alignItems: 'center',
                  gap: 10,
                  justifyContent: collapsed ? 'center' : 'flex-start',
                  marginBottom: collapsed ? 8 : 10,
                }}
              >
                <Avatar
                  size={34}
                  style={{ backgroundColor: '#1E3A8A', color: '#FFFFFF', fontWeight: 600, flexShrink: 0 }}
                >
                  {getInitials(user.fullName)}
                </Avatar>
                {!collapsed && (
                  <div style={{ minWidth: 0, flex: 1 }}>
                    <div
                      style={{
                        fontSize: 13,
                        fontWeight: 600,
                        color: '#0F172A',
                        whiteSpace: 'nowrap',
                        overflow: 'hidden',
                        textOverflow: 'ellipsis',
                      }}
                    >
                      {user.fullName}
                    </div>
                    <div
                      style={{
                        fontSize: 11,
                        color: '#64748B',
                        whiteSpace: 'nowrap',
                        overflow: 'hidden',
                        textOverflow: 'ellipsis',
                      }}
                    >
                      {ROLE_LABELS[user.role]}
                    </div>
                  </div>
                )}
              </div>
              <Tooltip title={collapsed ? 'Sign out' : undefined}>
                <Button
                  block
                  size="small"
                  icon={<LogoutOutlined />}
                  onClick={handleLogout}
                >
                  {!collapsed && 'Sign out'}
                </Button>
              </Tooltip>
            </div>
          )}
        </div>
      </Sider>

      <Content style={{ padding: '24px 32px', maxWidth: 1440, width: '100%', margin: '0 auto' }}>
        <Outlet />
      </Content>
    </Layout>
  );
};
