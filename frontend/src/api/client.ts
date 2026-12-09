import axios, { AxiosError } from 'axios';
import { ProblemDetails, NormalizedError } from './types';

export const apiClient = axios.create({
  baseURL: import.meta.env.VITE_API_BASE_URL || 'http://localhost:8080',
  timeout: 10000,
  headers: { 'Content-Type': 'application/json' },
});

// Normalises ProblemDetails / network failures into one shape so the UI never sees raw axios errors.
apiClient.interceptors.response.use(
  (response) => response,
  (error: AxiosError<ProblemDetails>) => {
    const normalized: NormalizedError = { kind: 'unknown', message: error.message, raw: error };

    if (error.code === 'ECONNABORTED' || error.code === 'ETIMEDOUT') {
      normalized.kind = 'timeout';
    } else if (!error.response) {
      normalized.kind = 'network';
    } else {
      normalized.kind = 'api';
      normalized.status = error.response.status;
      const data = error.response.data;
      if (data && typeof data === 'object') {
        normalized.code = data.code;
        normalized.detail = data.detail;
        normalized.message = data.detail || data.title || error.message;
      }
    }
    return Promise.reject(normalized);
  }
);
