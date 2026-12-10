import { apiClient } from './client';
import {
  CreatePaymentRequest,
  CreateStudentRequest,
  PaymentResult,
  ReversalResult,
  StudentDetail,
  StudentSummary,
} from './types';

export interface StudentFilters {
  name: string;
  mobile: string;
  branchId: string;
  programId: string;
}

export const fetchStudents = async (filters: StudentFilters) =>
  (
    await apiClient.get<StudentSummary[]>('/students', {
      params: {
        name: filters.name || undefined,
        mobile: filters.mobile || undefined,
        branchId: filters.branchId || undefined,
        programId: filters.programId || undefined,
      },
    })
  ).data;
export const fetchStudent = async (id: string) =>
  (await apiClient.get<StudentDetail>(`/students/${id}`)).data;
export const createStudent = async (body: CreateStudentRequest) =>
  (await apiClient.post<StudentDetail>('/students', body)).data;

export const createPayment = async (
  studentId: string,
  body: CreatePaymentRequest,
  idempotencyKey: string
) =>
  (
    await apiClient.post<PaymentResult>(`/students/${studentId}/payments`, body, {
      headers: { 'Idempotency-Key': idempotencyKey },
    })
  ).data;

export const reversePayment = async (paymentId: string, reason: string) =>
  (await apiClient.post<ReversalResult>(`/payments/${paymentId}/reversal`, { reason })).data;
