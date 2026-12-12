import React from 'react';
import { Breadcrumb } from 'antd';
import type { BreadcrumbProps } from 'antd';

export interface PageHeaderProps {
  eyebrow?: string;
  title: string;
  subtitle?: string;
  breadcrumbItems?: BreadcrumbProps['items'];
  actions?: React.ReactNode;
}

export const PageHeader: React.FC<PageHeaderProps> = ({
  eyebrow,
  title,
  subtitle,
  breadcrumbItems,
  actions,
}) => (
  <div
    style={{
      paddingBottom: 16,
      marginBottom: 20,
      borderBottom: '1px solid #E2E8F0',
      display: 'flex',
      justifyContent: 'space-between',
      alignItems: 'flex-end',
      flexWrap: 'wrap',
      gap: 12,
    }}
  >
    <div>
      {breadcrumbItems && breadcrumbItems.length > 0 && (
        <Breadcrumb items={breadcrumbItems} style={{ marginBottom: 6, fontSize: 12 }} />
      )}
      {eyebrow && (
        <div
          style={{
            fontSize: 11,
            fontWeight: 600,
            letterSpacing: '0.06em',
            textTransform: 'uppercase',
            color: '#64748B',
            marginBottom: 4,
          }}
        >
          {eyebrow}
        </div>
      )}
      <h1
        style={{
          margin: 0,
          fontSize: 22,
          fontWeight: 600,
          color: '#0F172A',
          lineHeight: 1.3,
        }}
      >
        {title}
      </h1>
      {subtitle && (
        <div style={{ marginTop: 4, fontSize: 13, color: '#64748B' }}>{subtitle}</div>
      )}
    </div>
    {actions && (
      <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>{actions}</div>
    )}
  </div>
);
