import { apiClient } from './client';
import { CollectionReport, DueReport } from './types';

export const fetchCollections = async (branchId: string, date: string) =>
  (await apiClient.get<CollectionReport>(`/branches/${branchId}/collections`, { params: { date } }))
    .data;
export const fetchDueReport = async (branchId: string) =>
  (await apiClient.get<DueReport>(`/branches/${branchId}/due-report`)).data;
