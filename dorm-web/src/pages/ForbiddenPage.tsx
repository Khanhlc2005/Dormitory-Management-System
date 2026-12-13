import React from 'react';
import { Button, Result } from 'antd';
import { useNavigate } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';
import { ROLE_HOME_ROUTE } from '../auth/roles';

export const ForbiddenPage: React.FC = () => {
  const { user } = useAuth();
  const navigate = useNavigate();

  const home = user ? ROLE_HOME_ROUTE[user.role] : '/login';

  return (
    <div
      style={{
        minHeight: '80vh',
        display: 'flex',
        alignItems: 'center',
        justifyContent: 'center',
      }}
    >
      <Result
        status="403"
        title="403 Forbidden"
        subTitle="Your current role does not have access to this page."
        extra={
          <Button type="primary" onClick={() => navigate(home, { replace: true })}>
            Back to home page
          </Button>
        }
      />
    </div>
  );
};
