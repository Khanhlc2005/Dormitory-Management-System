import React, { useState } from 'react';
import { zodResolver } from '@hookform/resolvers/zod';
import { Alert, Button, Form, Input } from 'antd';
import { Controller, useForm } from 'react-hook-form';
import { Link } from 'react-router-dom';
import { apiClient, parseApiError } from '../../../api/client';
import type { components } from '../../../api/schema';
import { registerSchema, vietnamToday, type RegisterFormValues } from './registerSchema';

type RegisterRequest = components['schemas']['RegisterRequest'];

const EMPTY_VALUES: RegisterFormValues = {
  studentCode: '',
  fullName: '',
  dateOfBirth: '',
  phone: '',
  email: '',
  password: '',
  confirmPassword: '',
};

const FIELDS: { name: keyof RegisterFormValues; label: string; type?: string; autoComplete?: string }[] = [
  { name: 'studentCode', label: 'Student code' },
  { name: 'fullName', label: 'Full name', autoComplete: 'name' },
  { name: 'dateOfBirth', label: 'Date of birth', type: 'date', autoComplete: 'bday' },
  { name: 'phone', label: 'Phone number', type: 'tel', autoComplete: 'tel' },
  { name: 'email', label: 'Email', type: 'email', autoComplete: 'email' },
  { name: 'password', label: 'Password', type: 'password', autoComplete: 'new-password' },
  { name: 'confirmPassword', label: 'Confirm password', type: 'password', autoComplete: 'new-password' },
];

export const RegisterForm: React.FC = () => {
  const [notice, setNotice] = useState<{ type: 'success' | 'info' | 'error'; message: string } | null>(null);
  const [submitting, setSubmitting] = useState(false);

  const {
    control,
    handleSubmit,
    reset,
    setError,
    formState: { errors },
  } = useForm<RegisterFormValues>({
    resolver: zodResolver(registerSchema),
    defaultValues: EMPTY_VALUES,
  });

  const onSubmit = async ({ confirmPassword: _confirm, ...values }: RegisterFormValues) => {
    setNotice(null);
    setSubmitting(true);
    try {
      const body: RegisterRequest = values;
      await apiClient.post('/api/auth/register', body);
      reset(EMPTY_VALUES);
      setNotice({
        type: 'success',
        message: 'Registration successful. Your profile is awaiting approval. You can now sign in.',
      });
    } catch (err) {
      const apiError = parseApiError(err);
      // Server trả tên trường kiểu PascalCase ("Email"), form dùng camelCase.
      for (const [key, messages] of Object.entries(apiError.fieldErrors ?? {})) {
        const field = FIELDS.find((f) => f.name.toLowerCase() === key.toLowerCase());
        if (field) setError(field.name, { message: messages[0] });
      }
      // TODO(M1 Phase 5): bỏ nhánh 501 khi POST /api/auth/register chạy thật.
      setNotice(
        apiError.status === 501
          ? { type: 'info', message: 'Registration is not available yet. Please try again later.' }
          : {
              type: 'error',
              message: apiError.ruleCode ? `${apiError.ruleCode}: ${apiError.message}` : apiError.message,
            },
      );
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <Form layout="vertical" onFinish={handleSubmit(onSubmit)}>
      {notice && (
        <Alert type={notice.type} showIcon title={notice.message} style={{ marginBottom: 16 }} />
      )}

      {FIELDS.map(({ name, label, type, autoComplete }) => (
        <Form.Item
          key={name}
          label={label}
          htmlFor={`register-${name}`}
          validateStatus={errors[name] ? 'error' : undefined}
          help={errors[name]?.message}
          style={{ marginBottom: 14 }}
        >
          <Controller
            name={name}
            control={control}
            render={({ field }) => {
              const props = { ...field, id: `register-${name}`, autoComplete };
              return type === 'password' ? (
                <Input.Password {...props} />
              ) : (
                <Input {...props} type={type} max={type === 'date' ? vietnamToday() : undefined} />
              );
            }}
          />
        </Form.Item>
      ))}

      <Button type="primary" htmlType="submit" block loading={submitting} size="large">
        Register
      </Button>

      {notice?.type === 'success' && (
        <div style={{ textAlign: 'center', marginTop: 12 }}>
          <Link to="/login">Go to the sign-in page</Link>
        </div>
      )}
    </Form>
  );
};
