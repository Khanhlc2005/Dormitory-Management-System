import React, { useState } from 'react';
import { AuditOutlined, LockOutlined, MailOutlined } from '@ant-design/icons';
import { zodResolver } from '@hookform/resolvers/zod';
import { Alert, Button, Form, Input, Segmented, Typography } from 'antd';
import { Controller, useForm } from 'react-hook-form';
import { Navigate, useLocation, useNavigate } from 'react-router-dom';
import { z } from 'zod';
import { parseApiError } from '../api/client';
import { useAuth } from '../auth/AuthContext';
import { ROLE_HOME_ROUTE } from '../auth/roles';
import { RegisterForm } from '../features/housing/auth/RegisterForm';

const loginSchema = z.object({
  email: z.string().trim().email('Invalid email format.'),
  password: z.string().min(1, 'Please enter your password.'),
});

type LoginFormValues = z.infer<typeof loginSchema>;

export const LoginPage: React.FC = () => {
  const { isAuthenticated, user, login } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const activeTab = location.pathname === '/register' ? 'register' : 'signin';
  const justRegistered = Boolean((location.state as { registered?: boolean } | null)?.registered);
  const [submitError, setSubmitError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  const {
    control,
    handleSubmit,
    formState: { errors },
  } = useForm<LoginFormValues>({
    resolver: zodResolver(loginSchema),
    defaultValues: { email: '', password: '' },
  });

  if (isAuthenticated && user) {
    return <Navigate to={ROLE_HOME_ROUTE[user.role]} replace />;
  }

  const onSubmit = async (values: LoginFormValues) => {
    setSubmitError(null);
    setSubmitting(true);
    try {
      const loggedInUser = await login(values);
      navigate(ROLE_HOME_ROUTE[loggedInUser.role], { replace: true });
    } catch (err) {
      setSubmitError(parseApiError(err).message);
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div
      style={{
        minHeight: '100vh',
        background: '#F8FAFC',
        display: 'flex',
        alignItems: 'center',
        justifyContent: 'center',
        padding: '32px 16px',
      }}
    >
      <div
        style={{
          width: '100%',
          maxWidth: 440,
          background: '#FFFFFF',
          border: '1px solid #E2E8F0',
          borderRadius: 12,
          padding: '32px 28px',
          boxShadow: '0 4px 16px rgba(15, 23, 42, 0.04)',
        }}
      >
        <div
          style={{
            display: 'flex',
            alignItems: 'center',
            gap: 10,
            marginBottom: 24,
          }}
        >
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
              fontSize: 16,
            }}
          >
            <AuditOutlined />
          </div>
          <div style={{ fontWeight: 700, fontSize: 16, color: '#0F172A' }}>
            SSI Dormitory
          </div>
        </div>

        <Segmented
          block
          value={activeTab}
          onChange={(val) => {
            navigate(val === 'register' ? '/register' : '/login', { replace: true });
            setSubmitError(null);
          }}
          options={[
            { label: 'Sign in', value: 'signin' },
            { label: 'Register as resident', value: 'register' },
          ]}
          style={{ marginBottom: 24 }}
        />

          {activeTab === 'signin' ? (
            <>
              <Typography.Title level={3} style={{ margin: '0 0 4px', color: '#0F172A' }}>
                Welcome back
              </Typography.Title>
              <Typography.Paragraph style={{ fontSize: 13, color: '#64748B', marginBottom: 20 }}>
                Sign in with your dormitory account.
              </Typography.Paragraph>

              {justRegistered && (
                <Alert
                  type="success"
                  showIcon
                  title="Registration successful. Your profile is awaiting approval. You can now sign in."
                  style={{ marginBottom: 16 }}
                />
              )}

              {submitError && (
                <Alert type="error" showIcon message={submitError} style={{ marginBottom: 16 }} />
              )}

              <Form layout="vertical" onFinish={handleSubmit(onSubmit)}>
                <Form.Item
                  label="Email"
                  validateStatus={errors.email ? 'error' : undefined}
                  help={errors.email?.message}
                >
                  <Controller
                    name="email"
                    control={control}
                    render={({ field }) => (
                      <Input
                        {...field}
                        size="large"
                        prefix={<MailOutlined style={{ color: '#94A3B8' }} />}
                        placeholder="admin@dorm.test"
                        autoComplete="username"
                      />
                    )}
                  />
                </Form.Item>

                <Form.Item
                  label="Password"
                  validateStatus={errors.password ? 'error' : undefined}
                  help={errors.password?.message}
                >
                  <Controller
                    name="password"
                    control={control}
                    render={({ field }) => (
                      <Input.Password
                        {...field}
                        size="large"
                        prefix={<LockOutlined style={{ color: '#94A3B8' }} />}
                        placeholder="••••••••"
                        autoComplete="current-password"
                      />
                    )}
                  />
                </Form.Item>

                <Button type="primary" htmlType="submit" block loading={submitting} size="large">
                  Sign in
                </Button>
              </Form>
            </>
          ) : (
            <div>
              <Typography.Title level={3} style={{ margin: '0 0 4px', color: '#0F172A' }}>
                Register as resident
              </Typography.Title>
              <Typography.Paragraph style={{ fontSize: 13, color: '#64748B', marginBottom: 16 }}>
                Create a resident account for dormitory approval (BR-07, BR-10).
              </Typography.Paragraph>
              <RegisterForm />
            </div>
          )}
      </div>
    </div>
  );
};
