import React, { useEffect } from 'react';
import { zodResolver } from '@hookform/resolvers/zod';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Alert, Form, Input, message, Modal, Select } from 'antd';
import { Controller, useForm } from 'react-hook-form';
import { z } from 'zod';
import { parseApiError } from '../../api/client';
import { serviceApi } from './serviceApi';

const createRepairSchema = z.object({
  roomId: z.number().int().positive('Please select a room.'),
  title: z
    .string()
    .trim()
    .min(1, 'Title is required.')
    .max(100, 'Title must be at most 100 characters (BR-36).'),
  description: z
    .string()
    .trim()
    .max(1000, 'Description must be at most 1,000 characters (BR-36).'),
});

type CreateRepairFormValues = z.infer<typeof createRepairSchema>;

interface CreateRepairModalProps {
  open: boolean;
  isResident: boolean;
  onClose: () => void;
}

export const CreateRepairModal: React.FC<CreateRepairModalProps> = ({
  open,
  isResident,
  onClose,
}) => {
  const queryClient = useQueryClient();

  const { data: rooms = [], isLoading: loadingRooms } = useQuery({
    queryKey: ['repair-available-rooms'],
    queryFn: serviceApi.listAvailableRooms,
    enabled: open,
  });

  const {
    control,
    handleSubmit,
    reset,
    setValue,
    watch,
    formState: { errors },
  } = useForm<CreateRepairFormValues>({
    resolver: zodResolver(createRepairSchema),
    defaultValues: { roomId: 0, title: '', description: '' },
  });

  const titleValue = watch('title') ?? '';
  const descValue = watch('description') ?? '';

  useEffect(() => {
    if (open) {
      reset({
        roomId: rooms.length === 1 ? rooms[0].id : 0,
        title: '',
        description: '',
      });
    }
  }, [open, rooms, reset]);

  useEffect(() => {
    if (open && rooms.length === 1) {
      setValue('roomId', rooms[0].id, { shouldValidate: true });
    }
  }, [open, rooms, setValue]);

  const createMutation = useMutation({
    mutationFn: serviceApi.createRepair,
    onSuccess: (created) => {
      message.success(`Created repair request ${created.requestNo}.`);
      queryClient.invalidateQueries({ queryKey: ['repairs'] });
      queryClient.invalidateQueries({ queryKey: ['sidebar-open-repairs'] });
      queryClient.invalidateQueries({ queryKey: ['dashboard-summary'] });
      onClose();
    },
    onError: (err) => {
      message.error(parseApiError(err).message);
    },
  });

  const onSubmit = (values: CreateRepairFormValues) => {
    createMutation.mutate(values);
  };

  return (
    <Modal
      open={open}
      title={isResident ? 'Report a problem' : 'New repair request'}
      okText="Submit request"
      cancelText="Cancel"
      okButtonProps={{ loading: createMutation.isPending, disabled: rooms.length === 0 }}
      onOk={handleSubmit(onSubmit)}
      onCancel={onClose}
      destroyOnHidden
    >
      {!loadingRooms && rooms.length === 0 && (
        <Alert
          type="warning"
          showIcon
          message={
            isResident
              ? 'You do not have an active room contract today (BR-36).'
              : 'There are no active rooms in the system.'
          }
          style={{ marginBottom: 16 }}
        />
      )}

      <Form layout="vertical">
        <Form.Item
          label="Room"
          required
          validateStatus={errors.roomId ? 'error' : undefined}
          help={errors.roomId?.message}
        >
          <Controller
            name="roomId"
            control={control}
            render={({ field }) => (
              <Select
                loading={loadingRooms}
                placeholder="Select a room..."
                value={field.value > 0 ? field.value : undefined}
                onChange={(v) => field.onChange(v)}
                options={rooms.map((r) => ({
                  value: r.id,
                  label: `${r.roomNumber} · Building ${r.buildingCode} (${r.buildingName})`,
                }))}
              />
            )}
          />
        </Form.Item>

        <Form.Item
          label={
            <div style={{ display: 'flex', justifyContent: 'space-between', width: '100%', gap: 12 }}>
              <span>Title</span>
              <span className="tabular-nums" style={{ fontSize: 12, color: '#64748B' }}>
                {titleValue.length}/100
              </span>
            </div>
          }
          required
          validateStatus={errors.title ? 'error' : undefined}
          help={errors.title?.message}
        >
          <Controller
            name="title"
            control={control}
            render={({ field }) => (
              <Input
                {...field}
                maxLength={100}
                placeholder="e.g. Noisy ceiling fan, leaking sink faucet..."
              />
            )}
          />
        </Form.Item>

        <Form.Item
          label={
            <div style={{ display: 'flex', justifyContent: 'space-between', width: '100%', gap: 12 }}>
              <span>Description</span>
              <span className="tabular-nums" style={{ fontSize: 12, color: '#64748B' }}>
                {descValue.length}/1,000
              </span>
            </div>
          }
          validateStatus={errors.description ? 'error' : undefined}
          help={errors.description?.message}
        >
          <Controller
            name="description"
            control={control}
            render={({ field }) => (
              <Input.TextArea
                {...field}
                rows={4}
                maxLength={1000}
                placeholder="Describe the issue location and details..."
              />
            )}
          />
        </Form.Item>
      </Form>
    </Modal>
  );
};
