export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  hasPreviousPage: boolean;
  hasNextPage: boolean;
}

export interface UserProfile {
  id: string;
  email: string;
  fullName: string;
  avatarUrl?: string;
  roles: string[];
  permissions: string[];
}

export interface AuthResponse {
  accessToken: string;
  refreshToken: string;
  expiresAt: string;
  user: UserProfile;
}

export type ProjectStatus = 1 | 2 | 3 | 4 | 5;
export type ProjectPriority = 1 | 2 | 3 | 4;
export type WorkTaskStatus = 1 | 2 | 3 | 4;
export type TaskPriority = 1 | 2 | 3 | 4;
export type EmploymentStatus = 1 | 2 | 3 | 4;

export interface ProjectDto {
  id: string;
  name: string;
  code: string;
  description?: string;
  startDate: string;
  endDate?: string;
  budget: number;
  priority: ProjectPriority;
  status: ProjectStatus;
  rowVersion: string;
  memberCount: number;
  taskCount: number;
  createdAt: string;
}

export interface ProjectOverviewDto {
  id: string;
  name: string;
  code: string;
  status: ProjectStatus;
  priority: ProjectPriority;
  startDate: string;
  endDate?: string;
  budget: number;
  totalTasks: number;
  completedTasks: number;
  inProgressTasks: number;
  overdueTasks: number;
  completionPercentage: number;
  totalEstimatedHours: number;
  totalActualHours: number;
  members: Array<{
    userId: string;
    fullName: string;
    email: string;
    role: number;
    joinedAt: string;
  }>;
}

export interface SubtaskDto {
  id: string;
  title: string;
  isCompleted: boolean;
  sortOrder: number;
}

export interface TaskDto {
  id: string;
  projectId: string;
  projectName: string;
  title: string;
  description?: string;
  status: WorkTaskStatus;
  priority: TaskPriority;
  estimatedHours: number;
  actualHours: number;
  dueDate?: string;
  completedAt?: string;
  rowVersion: string;
  assignees: Array<{ userId: string; fullName: string; email: string; assignedAt: string }>;
  subtasks: SubtaskDto[];
  createdAt: string;
}

export interface TaskHistoryDto {
  id: string;
  changedById: string;
  changedByName: string;
  fieldName: string;
  oldValue?: string;
  newValue?: string;
  changedAt: string;
}

export interface EmployeeDto {
  id: string;
  userId?: string;
  departmentId: string;
  departmentName: string;
  employeeCode: string;
  fullName: string;
  email: string;
  phoneNumber?: string;
  jobTitle: string;
  hireDate: string;
  status: EmploymentStatus;
  createdAt: string;
}

export interface DepartmentDto {
  id: string;
  name: string;
  code: string;
  description?: string;
  employeeCount: number;
}

export interface DashboardSummaryDto {
  activeProjectsCount: number;
  totalTasksCount: number;
  overdueTasksCount: number;
  taskCompletionRate: number;
  tasksByStatus: Array<{ status: WorkTaskStatus; count: number }>;
}

export interface OverdueTaskReportDto {
  taskId: string;
  title: string;
  projectId: string;
  projectName: string;
  priority: TaskPriority;
  status: WorkTaskStatus;
  dueDate: string;
  daysOverdue: number;
}

export interface NotificationDto {
  id: string;
  title: string;
  message: string;
  type: number;
  isRead: boolean;
  createdAt: string;
}

export interface AuditLogDto {
  id: string;
  userEmail?: string;
  action: number;
  entityName: string;
  entityId?: string;
  ipAddress?: string;
  createdAt: string;
}

export interface RoleDto {
  id: string;
  name: string;
  description?: string;
  isSystemRole: boolean;
  permissions: string[];
}
