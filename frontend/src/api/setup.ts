import { apiClient } from './client';
import { Branch, Course, CreateProgramRequest, Program } from './types';

export const fetchBranches = async () => (await apiClient.get<Branch[]>('/branches')).data;
export const createBranch = async (name: string) =>
  (await apiClient.post<Branch>('/branches', { name })).data;

export const fetchPrograms = async () => (await apiClient.get<Program[]>('/programs')).data;
export const createProgram = async (body: CreateProgramRequest) =>
  (await apiClient.post<Program>('/programs', body)).data;
export const updateCourseFee = async (courseId: string, fee: number) =>
  (await apiClient.patch<Course>(`/courses/${courseId}`, { fee })).data;
