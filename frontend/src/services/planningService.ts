import type {
  AutoGenerateGanttRequest,
  CreateScheduleTaskRequest,
  CurveCurrencyMode,
  CurveIndexType,
  GanttChart,
  InvestmentCurve,
  ScheduleTask,
  UpdateScheduleTaskRequest,
  UpdateTaskCrewRequest,
  UpdateTaskDependenciesRequest,
  UpdateWorkCalendarRequest,
} from '../types/planning';
import { apiRequest } from './apiClient';

export function getGantt(projectId: string, versionId: string): Promise<GanttChart> {
  return apiRequest<GanttChart>(`/api/projects/${projectId}/versions/${versionId}/gantt`);
}

export function createScheduleTask(
  projectId: string,
  versionId: string,
  payload: CreateScheduleTaskRequest,
): Promise<ScheduleTask> {
  return apiRequest<ScheduleTask>(`/api/projects/${projectId}/versions/${versionId}/gantt`, {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

export function updateScheduleTask(
  projectId: string,
  versionId: string,
  taskId: string,
  payload: UpdateScheduleTaskRequest,
): Promise<ScheduleTask> {
  return apiRequest<ScheduleTask>(
    `/api/projects/${projectId}/versions/${versionId}/gantt/${taskId}`,
    {
      method: 'PUT',
      body: JSON.stringify(payload),
    },
  );
}

export function deleteScheduleTask(
  projectId: string,
  versionId: string,
  taskId: string,
): Promise<void> {
  return apiRequest<void>(`/api/projects/${projectId}/versions/${versionId}/gantt/${taskId}`, {
    method: 'DELETE',
  });
}

export function autoGenerateGantt(
  projectId: string,
  versionId: string,
  payload: AutoGenerateGanttRequest,
): Promise<GanttChart> {
  return apiRequest<GanttChart>(
    `/api/projects/${projectId}/versions/${versionId}/gantt/autogenerate`,
    {
      method: 'POST',
      body: JSON.stringify(payload),
    },
  );
}

export function updateWorkCalendar(
  projectId: string,
  versionId: string,
  payload: UpdateWorkCalendarRequest,
): Promise<GanttChart> {
  return apiRequest<GanttChart>(`/api/projects/${projectId}/versions/${versionId}/gantt/calendar`, {
    method: 'PUT',
    body: JSON.stringify(payload),
  });
}

export function updateTaskCrew(
  projectId: string,
  versionId: string,
  taskId: string,
  payload: UpdateTaskCrewRequest,
): Promise<GanttChart> {
  return apiRequest<GanttChart>(
    `/api/projects/${projectId}/versions/${versionId}/gantt/tasks/${taskId}/crew`,
    {
      method: 'PUT',
      body: JSON.stringify(payload),
    },
  );
}

export function updateTaskDependencies(
  projectId: string,
  versionId: string,
  taskId: string,
  payload: UpdateTaskDependenciesRequest,
): Promise<GanttChart> {
  return apiRequest<GanttChart>(
    `/api/projects/${projectId}/versions/${versionId}/gantt/tasks/${taskId}/dependencies`,
    {
      method: 'PUT',
      body: JSON.stringify(payload),
    },
  );
}

export function resetDefaultDependencies(
  projectId: string,
  versionId: string,
): Promise<GanttChart> {
  return apiRequest<GanttChart>(
    `/api/projects/${projectId}/versions/${versionId}/gantt/reset-default-dependencies`,
    {
      method: 'POST',
    },
  );
}

export function getInvestmentCurve(
  projectId: string,
  versionId: string,
  currency: CurveCurrencyMode,
  indexType: CurveIndexType,
  basePeriod?: string | null,
): Promise<InvestmentCurve> {
  const params = new URLSearchParams();
  params.set('currency', currency);
  params.set('indexType', indexType);
  if (basePeriod && basePeriod.trim().length > 0) {
    params.set('basePeriod', basePeriod.trim());
  }
  return apiRequest<InvestmentCurve>(
    `/api/projects/${projectId}/versions/${versionId}/investment-curve?${params.toString()}`,
  );
}
