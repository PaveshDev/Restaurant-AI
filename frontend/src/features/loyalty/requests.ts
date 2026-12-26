import { apiClient } from '@/api/client';
import { isAxiosError } from 'axios';

export function problem(error: unknown) {
  if (!isAxiosError(error)) return 'Could not finish. Please try again.';
  if (error.response?.status === 429) return 'Too many requests. Try again in a minute.';
  if (error.response?.status === 403) return 'Your role cannot perform this action.';
  return error.response?.data?.detail || 'Check the information and try again.';
}

export async function download(path: string, name: string) {
  const response = await apiClient.get(path, { responseType: 'blob' });
  const url = URL.createObjectURL(response.data);
  const link = document.createElement('a');
  link.href = url;
  link.download = name;
  link.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}
