import axios, { AxiosError } from 'axios';
import type { ApiError, ProblemDetails } from './types';

export const AUTH_STORAGE_KEY = 'dorm_auth_session';
export const AUTH_UNAUTHORIZED_EVENT = 'dorm:unauthorized';

const baseURL = (import.meta.env.VITE_API_URL as string | undefined)?.trim() || '';

export const apiClient = axios.create({
  baseURL,
  headers: {
    'Content-Type': 'application/json',
  },
  timeout: 15000,
});

apiClient.interceptors.request.use((config) => {
  const raw = localStorage.getItem(AUTH_STORAGE_KEY);
  if (raw) {
    try {
      const session = JSON.parse(raw) as { token?: string };
      if (session.token) {
        config.headers.Authorization = `Bearer ${session.token}`;
      }
    } catch {
      localStorage.removeItem(AUTH_STORAGE_KEY);
    }
  }
  return config;
});

apiClient.interceptors.response.use(
  (response) => response,
  (error: AxiosError<ProblemDetails>) => {
    const status = error.response?.status ?? 0;
    const isLoginEndpoint = error.config?.url?.includes('/api/auth/login');

    if (status === 401 && !isLoginEndpoint) {
      localStorage.removeItem(AUTH_STORAGE_KEY);
      window.dispatchEvent(new CustomEvent(AUTH_UNAUTHORIZED_EVENT));
      if (!window.location.hash.startsWith('#/login')) {
        window.location.hash = '#/login';
      }
    }

    return Promise.reject(parseApiError(error));
  },
);

export function parseApiError(error: unknown): ApiError {
  if (isApiError(error)) return error;

  if (axios.isAxiosError<ProblemDetails>(error)) {
    const status = error.response?.status ?? 0;
    const data = error.response?.data;

    if (status === 0) {
      return {
        status: 0,
        title: 'Network Error',
        message: 'Không thể kết nối đến máy chủ. Vui lòng kiểm tra kết nối và thử lại.',
      };
    }

    const fieldErrors = data?.errors;
    const firstFieldMsg = fieldErrors
      ? Object.values(fieldErrors).flat().find(Boolean)
      : undefined;

    const message =
      firstFieldMsg ||
      data?.detail ||
      data?.title ||
      defaultMessageByStatus(status);

    return {
      status,
      title: data?.title || `HTTP ${status}`,
      message,
      ruleCode: data?.ruleCode,
      fieldErrors,
    };
  }

  return {
    status: 500,
    title: 'Unexpected Error',
    message: error instanceof Error ? error.message : 'Đã xảy ra lỗi không mong đợi.',
  };
}

function isApiError(err: unknown): err is ApiError {
  return (
    typeof err === 'object' &&
    err !== null &&
    'status' in err &&
    'message' in err &&
    'title' in err
  );
}

function defaultMessageByStatus(status: number): string {
  switch (status) {
    case 400:
      return 'Dữ liệu đầu vào không hợp lệ.';
    case 401:
      return 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.';
    case 403:
      return 'Bạn không có quyền thực hiện thao tác này.';
    case 404:
      return 'Không tìm thấy dữ liệu yêu cầu.';
    case 409:
      return 'Thao tác vi phạm quy tắc nghiệp vụ hoặc xung đột dữ liệu.';
    default:
      return 'Lỗi máy chủ không mong đợi. Vui lòng thử lại sau.';
  }
}
