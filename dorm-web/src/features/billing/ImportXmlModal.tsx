import React, { useState } from 'react';
import { InboxOutlined } from '@ant-design/icons';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { Alert, Modal, Table, Tag, Upload } from 'antd';
import { billingApi, errorText, importErrors, type ImportError } from './api';

/** UC10: chọn 1 file .xml (≤ 1 MB). Có lỗi thì không dòng nào được ghi, hiện bảng lỗi theo dòng/cột. */
export const ImportXmlModal: React.FC<{ onClose: () => void }> = ({ onClose }) => {
  const [file, setFile] = useState<File>();
  const queryClient = useQueryClient();
  const upload = useMutation({
    mutationFn: (f: File) => billingApi.importXml(f),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['billing'] }),
  });
  const errors: ImportError[] = upload.isError ? importErrors(upload.error) : [];

  return (
    <Modal
      open
      width={760}
      title="Import readings from XML"
      okText={upload.isSuccess ? 'Close' : 'Import'}
      okButtonProps={{ disabled: !file && !upload.isSuccess, loading: upload.isPending }}
      onOk={() => (upload.isSuccess ? onClose() : file && upload.mutate(file))}
      onCancel={onClose}
      destroyOnHidden
    >
      <Upload.Dragger
        accept=".xml"
        maxCount={1}
        beforeUpload={(f) => { setFile(f); upload.reset(); return false; }}
        onRemove={() => { setFile(undefined); upload.reset(); }}
      >
        <p className="ant-upload-drag-icon"><InboxOutlined /></p>
        <p className="ant-upload-text">Click or drag an .xml file here (max 1 MB, 500 readings)</p>
        <p className="ant-upload-hint">The file is checked against the XSD first, then the business rules. If any row fails, nothing is saved.</p>
      </Upload.Dragger>

      {upload.isSuccess && (
        <Alert type="success" showIcon style={{ marginTop: 16 }} title={`Imported ${upload.data.imported} reading(s).`} />
      )}
      {upload.isError && errors.length === 0 && (
        <Alert type="error" showIcon style={{ marginTop: 16 }} title={errorText(upload.error)} />
      )}
      {/* errors.length > 0: bảng lỗi theo dòng bên dưới */}
      {errors.length > 0 && (
        <>
          <Alert type="error" showIcon style={{ marginTop: 16, marginBottom: 12 }}
            title={`${errors.length} error(s). No rows were saved.`} />
          <Table<ImportError>
            size="small"
            rowKey={(_, i) => String(i)}
            pagination={{ pageSize: 8 }}
            dataSource={errors}
            columns={[
              { title: 'STAGE', dataIndex: 'stage', render: (v: string) => <Tag color={v === 'Business' ? 'orange' : 'red'}>{v}</Tag> },
              { title: 'LINE', dataIndex: 'line', render: (v: number | null, e) => (v ? `${v}:${e.position ?? ''}` : '—') },
              { title: 'PATH', dataIndex: 'path', render: (v: string | null) => <code style={{ fontSize: 12 }}>{v ?? '—'}</code> },
              { title: 'MESSAGE', dataIndex: 'message' },
            ]}
          />
        </>
      )}
    </Modal>
  );
};
