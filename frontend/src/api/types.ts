export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  code?: string;
  detail?: string;
}

export interface NormalizedError {
  kind: 'network' | 'timeout' | 'api' | 'unknown';
  status?: number;
  code?: string;
  detail?: string;
  message: string;
  raw?: unknown;
}

export interface Branch {
  id: string;
  name: string;
  code: number;
  createdAt: string;
}
export type BranchRef = Pick<Branch, 'id' | 'name' | 'code'>;

export interface Course {
  id: string;
  programId: string;
  name: string;
  currentFee: number;
}
export interface Program {
  id: string;
  name: string;
  createdAt: string;
  courses: Course[];
}
export interface CreateProgramRequest {
  name: string;
  courses: { name: string; fee: number }[];
}

export interface CreateStudentRequest {
  name: string;
  mobile: string;
  branchId: string;
  programId: string;
  courseIds: string[];
  discountPercent: number;
}

export interface StudentSummary {
  id: string;
  name: string;
  mobile: string;
  branch: BranchRef;
  program: { id: string; name: string };
  totalPayable: number;
  totalPaid: number;
  due: number;
  createdAt: string;
}

export interface StudentCourseLine {
  courseId: string;
  name: string;
  fee: number;
  discountShare: number;
  payable: number;
}
export interface StudentTotals {
  totalFee: number;
  discountPercent: number;
  discountAmount: number;
  totalPayable: number;
  totalPaid: number;
  due: number;
}
export interface PaymentReversal {
  id: string;
  receiptNo: string | null;
  reason: string;
  reversedAt: string;
  branch: BranchRef;
}
export interface PaymentItem {
  id: string;
  receiptNo: string;
  amount: number;
  branch: BranchRef;
  receivedAt: string;
  createdAt: string;
  reversal: PaymentReversal | null;
}
export interface StudentDetail {
  id: string;
  name: string;
  mobile: string;
  createdAt: string;
  branch: BranchRef;
  program: { id: string; name: string };
  courses: StudentCourseLine[];
  totals: StudentTotals;
  payments: PaymentItem[];
}

export type PayTotals = Pick<StudentTotals, 'totalPayable' | 'totalPaid' | 'due'>;
export interface CreatePaymentRequest {
  branchId: string;
  amount: number;
  receivedAt?: string;
}
export interface PaymentResult {
  id: string;
  studentId: string;
  receiptNo: string;
  amount: number;
  receivedAt: string;
  createdAt: string;
  branch: BranchRef;
  replayed: boolean;
  totals: PayTotals;
}
export interface ReversalResult {
  id: string;
  paymentId: string;
  receiptNo: string;
  paymentReceiptNo: string;
  amount: number;
  reason: string;
  reversedAt: string;
  branch: BranchRef;
  studentId: string;
  totals: PayTotals;
}

export interface CollectionPayment {
  id: string;
  receiptNo: string;
  studentId: string;
  studentName: string;
  amount: number;
  receivedAt: string;
}
export interface CollectionReversal {
  id: string;
  paymentId: string;
  receiptNo: string | null;
  paymentReceiptNo: string;
  studentId: string;
  studentName: string;
  amount: number;
  reason: string;
  reversedAt: string;
  paymentReceivedAt: string;
}
export interface CollectionReport {
  date: string;
  branch: BranchRef;
  payments: CollectionPayment[];
  reversals: CollectionReversal[];
  totals: {
    paymentsCount: number;
    paymentsTotal: number;
    reversalsCount: number;
    reversalsTotal: number;
    netTotal: number;
  };
}

export interface DueReport {
  branch: BranchRef;
  programs: {
    programId: string;
    programName: string;
    studentCount: number;
    totalPayable: number;
    totalPaid: number;
    totalDue: number;
  }[];
  totals: { studentCount: number; totalPayable: number; totalPaid: number; totalDue: number };
}
