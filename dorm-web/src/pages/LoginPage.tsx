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

const DEMO_ACCOUNTS = [
  { role: 'Dormitory Administrator', email: 'admin@dorm.test' },
  { role: 'Manager', email: 'manager@dorm.test' },
  { role: 'Finance Officer', email: 'finance@dorm.test' },
  { role: 'Maintenance Staff', email: 'staff@dorm.test' },
  { role: 'Resident', email: 'resident@dorm.test' },
];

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
    setValue,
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
        display: 'grid',
        gridTemplateColumns: 'minmax(360px, 1.05fr) minmax(400px, 1fr)',
        background: '#FFFFFF',
      }}
    >
      {/* Left Hero Panel (SSI Dormitory · Operations) */}
      <div
        style={{
          background: 'linear-gradient(160deg, #0F172A 0%, #1E293B 55%, #1E3A8A 100%)',
          color: '#F8FAFC',
          padding: '44px 52px',
          display: 'flex',
          flexDirection: 'column',
          justifyContent: 'space-between',
          borderRight: '1px solid #1E293B',
        }}
      >
        {/* Brand */}
        <div style={{ display: 'flex', alignItems: 'center', gap: 12 }}>
          <div
            style={{
              width: 38,
              height: 38,
              borderRadius: 8,
              background: '#2563EB',
              color: '#FFFFFF',
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
              fontSize: 18,
            }}
          >
            <AuditOutlined />
          </div>
          <div>
            <div style={{ fontWeight: 700, fontSize: 15, color: '#FFFFFF', lineHeight: 1.2 }}>
              SSI Dormitory
            </div>
            <div style={{ fontSize: 12, color: '#94A3B8' }}>Operations</div>
          </div>
        </div>

        {/* Center Headline */}
        <div style={{ maxWidth: 480, margin: '48px 0' }}>
          <div
            className="tabular-nums"
            style={{
              fontSize: 11,
              fontWeight: 600,
              letterSpacing: '0.1em',
              color: '#93C5FD',
              marginBottom: 16,
            }}
          >
            3 BUILDINGS · 18 ROOMS · 72 BEDS
          </div>
          <h1
            style={{
              margin: 0,
              fontSize: 38,
              fontWeight: 600,
              lineHeight: 1.18,
              letterSpacing: '-0.02em',
              color: '#FFFFFF',
            }}
          >
            Rooms, residents, readings and bills in one place.
          </h1>
          <p style={{ marginTop: 18, fontSize: 14, lineHeight: 1.6, color: '#CBD5E1' }}>
            Unified dormitory capacity, monthly utility billing, maintenance workflow, and audit
            history for every role.
          </p>
        </div>

        {/* Bottom 3-step strip */}
        <div
          style={{
            display: 'grid',
            gridTemplateColumns: 'repeat(3, 1fr)',
            gap: 16,
            paddingTop: 24,
            borderTop: '1px solid rgba(148, 163, 184, 0.2)',
          }}
        >
          {[
            { num: '01', label: 'Assign beds' },
            { num: '02', label: 'Bill monthly' },
            { num: '03', label: 'Fix what breaks' },
          ].map((step) => (
            <div key={step.num}>
              <div
                className="tabular-nums"
                style={{ fontSize: 12, fontWeight: 600, color: '#60A5FA', marginBottom: 4 }}
              >
                {step.num}
              </div>
              <div style={{ fontSize: 13, fontWeight: 500, color: '#E2E8F0' }}>{step.label}</div>
            </div>
          ))}
        </div>
      </div>

      {/* Right Auth Panel */}
      <div
        style={{
          background: '#F8FAFC',
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'center',
          padding: '40px 32px',
        }}
      >
        <div style={{ width: '100%', maxWidth: 420 }}>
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

              {/* Demo Accounts List */}
              <div style={{ marginTop: 24 }}>
                <div
                  style={{
                    fontSize: 11,
                    fontWeight: 600,
                    letterSpacing: '0.06em',
                    textTransform: 'uppercase',
                    color: '#64748B',
                    marginBottom: 8,
                  }}
                >
                  Demo accounts
                </div>
                <div style={{ display: 'flex', flexDirection: 'column', gap: 6 }}>
                  {DEMO_ACCOUNTS.map((acc) => (
                    <button
                      key={acc.email}
                      type="button"
                      onClick={() => setValue('email', acc.email, { shouldValidate: true })}
                      style={{
                        display: 'flex',
                        justifyContent: 'space-between',
                        alignItems: 'center',
                        width: '100%',
                        padding: '8px 12px',
                        background: '#FFFFFF',
                        border: '1px solid #E2E8F0',
                        borderRadius: 6,
                        cursor: 'pointer',
                        textAlign: 'left',
                      }}
                    >
                      <span style={{ fontSize: 13, fontWeight: 500, color: '#0F172A' }}>
                        {acc.role}
                      </span>
                      <span className="tabular-nums" style={{ fontSize: 12, color: '#2563EB' }}>
                        {acc.email}
                      </span>
                    </button>
                  ))}
                </div>
              </div>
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
    </div>
  );
};
