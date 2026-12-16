import { useState } from 'react';
import { zodResolver } from '@hookform/resolvers/zod';
import { Alert, Form, Input, InputNumber, Modal, Select, Switch } from 'antd';
import { Controller, useForm, type DefaultValues, type FieldValues, type Path } from 'react-hook-form';
import type { ZodType } from 'zod';
import { parseApiError } from '../../../api/client';
import { errorText } from './api';

export interface FieldDef<T> {
  name: Path<T>;
  label: string;
  kind?: 'text' | 'date' | 'number' | 'switch' | 'select';
  options?: string[];
  /** Chuỗi cố định, hoặc hàm theo giá trị đang nhập (ví dụ số giường tự tạo theo Capacity). */
  hint?: string | ((values: T) => string | undefined);
}

interface EntityFormModalProps<T extends FieldValues> {
  title: string;
  schema: ZodType<T, T>;
  fields: FieldDef<T>[];
  initialValues: DefaultValues<T>;
  onSubmit: (values: T) => Promise<unknown>;
  onClose: () => void;
}

/** Form thêm/sửa dùng chung cho Building, Room, nội thất. Chỉ mount khi đang mở nên state tự reset. */
export function EntityFormModal<T extends FieldValues>({
  title,
  schema,
  fields,
  initialValues,
  onSubmit,
  onClose,
}: EntityFormModalProps<T>) {
  const [failure, setFailure] = useState<string>();
  const {
    control,
    watch,
    handleSubmit,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<T>({ resolver: zodResolver(schema), defaultValues: initialValues });

  const values = watch();

  const submit = handleSubmit(async (values) => {
    setFailure(undefined);
    try {
      await onSubmit(values);
      onClose();
    } catch (error) {
      // Server trả tên trường kiểu PascalCase ("RoomNumber"), form dùng camelCase.
      let shownOnField = false;
      for (const [key, messages] of Object.entries(parseApiError(error).fieldErrors ?? {})) {
        const field = fields.find((f) => f.name.toLowerCase() === key.toLowerCase());
        if (field) {
          setError(field.name, { message: messages[0] });
          shownOnField = true;
        }
      }
      if (!shownOnField) setFailure(errorText(error));
    }
  });

  return (
    <Modal
      open
      title={title}
      okText="Save"
      okButtonProps={{ htmlType: 'submit', loading: isSubmitting }}
      onOk={() => void submit()}
      onCancel={onClose}
    >
      {failure && <Alert type="error" showIcon title={failure} style={{ marginBottom: 16 }} />}
      <Form layout="vertical" onFinish={() => void submit()}>
        {fields.map(({ name, label, kind = 'text', options, hint }) => (
          <Form.Item
            key={name}
            label={label}
            htmlFor={`housing-${name}`}
            extra={typeof hint === 'function' ? hint(values) : hint}
            validateStatus={errors[name] ? 'error' : undefined}
            help={errors[name]?.message as string | undefined}
          >
            <Controller
              name={name}
              control={control}
              render={({ field }) => {
                const id = `housing-${name}`;
                switch (kind) {
                  case 'number':
                    return <InputNumber id={id} value={field.value} onChange={field.onChange} style={{ width: '100%' }} />;
                  case 'switch':
                    return <Switch id={id} checked={field.value} onChange={field.onChange} />;
                  case 'select':
                    return (
                      <Select
                        id={id}
                        value={field.value}
                        onChange={field.onChange}
                        options={options?.map((value) => ({ value, label: value }))}
                      />
                    );
                  default:
                    return <Input {...field} id={id} type={kind === 'date' ? 'date' : undefined} />;
                }
              }}
            />
          </Form.Item>
        ))}
        {/* Cho phép nhấn Enter để lưu. */}
        <button type="submit" hidden />
      </Form>
    </Modal>
  );
}
