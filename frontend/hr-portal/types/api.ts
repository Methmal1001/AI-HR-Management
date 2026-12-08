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
