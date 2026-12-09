export interface PagedResult<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

export interface EmployeeListItem {
  id: number
  employeeCode: string
  fullName: string
  email: string
  department: string
  designation: string
  employmentType: string
  employmentStatus: string
  workLocation: string
}

export interface EmployeeDetail {
  id: number
  employeeCode: string
  firstName: string
  lastName: string
  email: string
  phoneNumber: string
  address: string
  dateOfBirth: string
  dateOfJoining: string
  departmentId: number
  department: string
  designationId: number
  designation: string
  employmentType: string
  employmentStatus: string
  reportingManagerId: number | null
  reportingManager: string | null
  workLocation: string
  shiftId: number
  shift: string
  createdAt: string
  updatedAt: string
}

export interface Department {
  id: number
  code: string
  name: string
  description: string | null
  headcount: number
}

export interface AttendanceDaySummary {
  present: number
  late: number
  absent: number
  onLeave: number
  halfDay: number
  missingPunch: number
  arrivedBeforeCutoff: number
  cutoff: string
}

export interface DashboardSummary {
  totalEmployees: number
  totalDepartments: number
  pendingLeaveApplications: number
  attendanceDate: string | null
  attendance: AttendanceDaySummary | null
  departmentHeadcount: { department: string; headcount: number }[]
}

export interface ApiError {
  status: number
  message: string
}

// ------------------------------------------------------------------ modules

export interface EmployeeRef {
  id: number
  code: string
  name: string
  department: string
}

export interface Designation {
  id: number
  title: string
  grade: string | null
  departmentId: number
  department: string
  isActive: boolean
  headcount: number
}

export interface Shift {
  id: number
  name: string
  startTime: string
  endTime: string
  breakMinutes: number
  graceMinutes: number
  isActive: boolean
  headcount: number
}

export interface Holiday {
  id: number
  holidayDate: string
  name: string
  holidayType: string
  description: string | null
}

export interface EmployeeDocument {
  id: number
  employee: EmployeeRef
  documentType: string
  fileName: string
  contentType: string | null
  fileSizeBytes: number
  createdAt: string
}

export interface AttendanceRecord {
  id: number
  attendanceDate: string
  employee: EmployeeRef
  inTime: string | null
  outTime: string | null
  breakMinutes: number
  workMinutes: number | null
  statusCode: string
  status: string
  shift: string
  source: string
  isSuspicious: boolean
  remarks: string | null
}

export interface StatusCount {
  code: string
  name: string
  count: number
}

export interface AttendanceSummary {
  from: string | null
  to: string | null
  firstAvailable: string | null
  lastAvailable: string | null
  totalRecords: number
  suspiciousRecords: number
  byStatus: StatusCount[]
}

export interface LeaveApplication {
  id: number
  employee: EmployeeRef
  leaveType: string
  startDate: string
  endDate: string
  totalDays: number
  reason: string | null
  status: string
  approvedBy: string | null
  appliedAt: string
  decidedAt: string | null
}

export interface LeaveBalance {
  id: number
  employee: EmployeeRef
  leaveType: string
  year: number
  entitledDays: number
  usedDays: number
  remainingDays: number
}

export interface LeaveType {
  id: number
  code: string
  name: string
  annualEntitlementDays: number
  isPaid: boolean
  requiresDocument: boolean
}

export interface LeaveSummary {
  pending: number
  approved: number
  rejected: number
  approvedDaysThisYear: number
  leaveTypes: LeaveType[]
}

export interface Payroll {
  id: number
  employee: EmployeeRef
  payYear: number
  payMonth: number
  basicSalary: number
  allowances: number
  overtimePay: number
  grossSalary: number
  epfEmployee: number
  epfEmployer: number
  etf: number
  otherDeductions: number
  netSalary: number
}

export interface Period {
  year: number
  month: number
}

export interface PayrollSummary {
  year: number | null
  month: number | null
  employees: number
  totalGross: number
  totalNet: number
  totalEpfEmployee: number
  totalEpfEmployer: number
  totalEtf: number
  totalOvertime: number
  periods: Period[]
}

export interface PolicyListItem {
  id: number
  policyCode: string
  title: string
  categoryId: number
  category: string
  effectiveDate: string
  currentVersion: string
  approvalStatus: string
  isSample: boolean
}

export interface PolicyVersion {
  id: number
  versionNumber: string
  effectiveDate: string
  approvalStatus: string
  changeSummary: string | null
  createdAt: string
}

export interface PolicyDetail {
  id: number
  policyCode: string
  title: string
  category: string
  content: string
  effectiveDate: string
  currentVersion: string
  approvalStatus: string
  sourceDocument: string | null
  isSample: boolean
  versions: PolicyVersion[]
}

export interface PerformanceReview {
  id: number
  employee: EmployeeRef
  reviewer: string | null
  reviewPeriodStart: string
  reviewPeriodEnd: string
  rating: number
  comments: string | null
  status: string
}

export interface TrainingRecord {
  id: number
  employee: EmployeeRef
  trainingTitle: string
  provider: string | null
  startDate: string
  endDate: string
  status: string
  score: number | null
  certificateIssued: boolean
}

export interface DisciplinaryRecord {
  id: number
  caseNumber: string
  employee: EmployeeRef
  incidentDate: string
  category: string
  description: string
  actionTaken: string
  status: string
  issuedBy: string | null
  closedDate: string | null
}

export interface User {
  id: number
  username: string
  email: string
  employeeCode: string | null
  employeeName: string | null
  roles: string[]
  isActive: boolean
  failedLoginCount: number
  lockoutEnd: string | null
  lastLoginAt: string | null
  createdAt: string
}

export interface Role {
  id: number
  name: string
  description: string | null
  userCount: number
  members: string[]
}

export interface AuditLog {
  id: number
  timestamp: string
  username: string | null
  action: string
  entityName: string | null
  entityId: string | null
  details: string | null
  ipAddress: string | null
}

export interface SystemSetting {
  id: number
  category: string
  key: string
  value: string
  description: string | null
  updatedAt: string
}

export interface DepartmentAttendanceRow {
  department: string
  employees: number
  present: number
  late: number
  absent: number
  onLeave: number
  halfDay: number
  missingPunch: number
  suspicious: number
  punctualityPercent: number
}

export interface MonthlyAttendanceReport {
  year: number
  month: number
  workingDays: number
  rows: DepartmentAttendanceRow[]
}

export interface LateArrivalRow {
  employee: EmployeeRef
  lateDays: number
  workedDays: number
  latePercent: number
  averageMinutesLate: number
}

export interface LeaveUsageRow {
  department: string
  leaveType: string
  applications: number
  days: number
}

export interface HeadcountRow {
  department: string
  employmentType: string
  workLocation: string
  employees: number
}

export interface ReportPeriods {
  attendanceMonths: Period[]
  firstDate: string | null
  lastDate: string | null
}

/** Column definition for <DataTable>. */
export interface Column {
  key: string
  label: string
  /** Column key sent to the API as sortBy; omit to make the column not sortable. */
  sort?: string
  align?: 'left' | 'right' | 'center'
  class?: string
}
