import React from 'react';
import { EmptyState } from '../components/common';
import { PageHeader } from '../layouts/PageHeader';

interface PlaceholderPageProps {
  eyebrow: string;
  title: string;
  subtitle: string;
  owner: string;
}

export const PlaceholderPage: React.FC<PlaceholderPageProps> = ({
  eyebrow,
  title,
  subtitle,
  owner,
}) => (
  <div>
    <PageHeader eyebrow={eyebrow} title={title} subtitle={subtitle} />
    <EmptyState
      title={`This module is under development (${owner})`}
      description="The route and permissions are ready in the shared frontend layout."
    />
  </div>
);
