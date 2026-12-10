export interface Branch {
  id: number;
  code: number;
  name: string;
  isActive: boolean;
  createdAt: string;
}

export interface Course {
  id: number;
  programId: number;
  name: string;
  fee: number;
}

export interface Program {
  id: number;
  name: string;
  isActive: boolean;
  courses: Course[];
}

export interface StudentListItem {
  id: number;
  name: string;
  mobile: string;
  branchId: number;
  branchName: string;
  programId: number;
  programName: string;
  totalPayable: number;
  totalPaid: number;
  due: number;
}

export interface StudentCourse {
  courseId: number;
  courseName: string;
  fee: number;
}

export interface Payment {
  id: number;
  studentId: number;
  studentName: string;
  branchId: number;
  branchName: string;
  amount: number;
  receiptNo: string;
  receivedAt: string;
  isReversed: boolean;
  cashierName: string | null;
}

export interface Reversal {
  id: number;
  paymentId: number;
  receiptNo: string;
  branchId: number;
  branchName: string;
  amount: number;
  reason: string;
  reversedAt: string;
  reversedBy: string | null;
}

export interface StudentDetails {
  id: number;
  name: string;
  mobile: string;
  branchId: number;
  branchName: string;
  programId: number;
  programName: string;
  discountPercent: number;
  totalFee: number;
  discountAmount: number;
  totalPayable: number;
  totalPaid: number;
  due: number;
  enrolledAt: string;
  courses: StudentCourse[];
  payments: Payment[];
  reversals: Reversal[];
}

export interface DailyCollection {
  branchId: number;
  branchName: string;
  date: string;
  paymentCount: number;
  paymentTotal: number;
  reversalCount: number;
  reversalTotal: number;
  netTotal: number;
  payments: Payment[];
  reversals: Reversal[];
}

export interface ProgramDue {
  programId: number;
  programName: string;
  studentCount: number;
  totalPayable: number;
  totalPaid: number;
  totalDue: number;
}

export interface BranchDueReport {
  branchId: number;
  branchName: string;
  studentCount: number;
  totalPayable: number;
  totalPaid: number;
  totalDue: number;
  programs: ProgramDue[];
}
