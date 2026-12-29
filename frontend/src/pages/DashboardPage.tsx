import React, { useEffect, useState } from 'react';
import { FolderKanban, CheckCircle2, AlertTriangle, ListTodo, RefreshCw } from 'lucide-react';
import { apiRequest } from '../lib/apiClient';
import { useAuth } from '../context/AuthContext';
import type { DashboardSummaryDto, OverdueTaskReportDto, WorkTaskStatus } from '../types/api';

const STATUS_LABELS: Record<WorkTaskStatus, { label: string; color: string }> = {
  1: { label: 'To Do', color: 'bg-slate-400' },
  2: { label: 'In Progress', color: 'bg-indigo-500' },
  3: { label: 'In Review', color: 'bg-amber-500' },
  4: { label: 'Done', color: 'bg-emerald-500' },
};

export const DashboardPage: React.FC = () => {
  const { hasPermission } = useAuth();
  const [summary, setSummary] = useState<DashboardSummaryDto | null>(null);
  const [overdue, setOverdue] = useState<OverdueTaskReportDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const loadData = async () => {
    setLoading(true);
    setError(null);
    try {
      if (!hasPermission('reports.view')) {
        setSummary(null);
        setOverdue([]);
        return;
      }
      const [dash, overdueList] = await Promise.all([
        apiRequest<DashboardSummaryDto>('/api/v1/reports/dashboard'),
        apiRequest<OverdueTaskReportDto[]>('/api/v1/reports/overdue-tasks'),
      ]);
      setSummary(dash);
      setOverdue(overdueList);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load dashboard');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    loadData();
  }, []);

  if (!hasPermission('reports.view')) {
    return (
      <div className="bg-white rounded-xl border border-slate-200 p-8 text-center">
        <h2 className="text-base font-semibold text-slate-900">Welcome to WorkSphere</h2>
        <p className="text-sm text-slate-500 mt-1">
          Use the sidebar to view your assigned Projects and Tasks.
        </p>
      </div>
    );
  }

  return (
    <div className="space-y-6">
      <div className="flex items-center justify-between">
        <div>
          <h2 className="text-base font-semibold text-slate-900">Executive Overview</h2>
          <p className="text-xs text-slate-500">Real-time metrics cached via Redis</p>
        </div>
        <button
          onClick={loadData}
          disabled={loading}
          className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg border border-slate-200 bg-white hover:bg-slate-50 text-xs font-medium text-slate-700"
        >
          <RefreshCw className={`h-3.5 w-3.5 ${loading ? 'animate-spin' : ''}`} />
          Refresh
        </button>
      </div>

      {error && (
        <div className="p-3 rounded-lg bg-rose-50 border border-rose-200 text-xs text-rose-700">{error}</div>
      )}

      {/* KPI Cards */}
      <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
        <KpiCard
          title="Active Projects"
          value={summary?.activeProjectsCount ?? 0}
          icon={<FolderKanban className="h-5 w-5 text-indigo-600" />}
          accent="bg-indigo-50"
        />
        <KpiCard
          title="Total Tasks"
          value={summary?.totalTasksCount ?? 0}
          icon={<ListTodo className="h-5 w-5 text-sky-600" />}
          accent="bg-sky-50"
        />
        <KpiCard
          title="Overdue Tasks"
          value={summary?.overdueTasksCount ?? 0}
          icon={<AlertTriangle className="h-5 w-5 text-rose-600" />}
          accent="bg-rose-50"
        />
        <KpiCard
          title="Completion Rate"
          value={`${summary?.taskCompletionRate ?? 0}%`}
          icon={<CheckCircle2 className="h-5 w-5 text-emerald-600" />}
          accent="bg-emerald-50"
        />
      </div>

      {/* Status Distribution */}
      <div className="grid grid-cols-1 lg:grid-cols-3 gap-6">
        <div className="bg-white rounded-xl border border-slate-200 p-5">
          <h3 className="text-sm font-semibold text-slate-900 mb-4">Tasks by Status</h3>
          <div className="space-y-3">
            {([1, 2, 3, 4] as WorkTaskStatus[]).map((st) => {
              const count = summary?.tasksByStatus.find((x) => x.status === st)?.count ?? 0;
              const total = summary?.totalTasksCount || 1;
              const pct = Math.round((count / total) * 100);
              return (
                <div key={st}>
                  <div className="flex justify-between text-xs mb-1">
                    <span className="font-medium text-slate-700">{STATUS_LABELS[st].label}</span>
                    <span className="text-slate-500">
                      {count} ({pct}%)
                    </span>
                  </div>
                  <div className="h-2 rounded-full bg-slate-100 overflow-hidden">
                    <div
                      className={`h-full rounded-full ${STATUS_LABELS[st].color} transition-all duration-300`}
                      style={{ width: `${pct}%` }}
                    />
                  </div>
                </div>
              );
            })}
          </div>
        </div>

        {/* Overdue Tasks Table */}
        <div className="lg:col-span-2 bg-white rounded-xl border border-slate-200 overflow-hidden">
          <div className="px-5 py-4 border-b border-slate-100 flex items-center justify-between">
            <h3 className="text-sm font-semibold text-slate-900">Overdue Tasks Attention</h3>
            <span className="text-xs font-medium text-rose-600 bg-rose-50 px-2 py-0.5 rounded-full">
              {overdue.length} overdue
            </span>
          </div>
          <div className="overflow-x-auto">
            <table className="w-full text-left text-xs">
              <thead className="bg-slate-50 text-slate-500 uppercase tracking-wider">
                <tr>
                  <th className="px-5 py-3 font-medium">Task</th>
                  <th className="px-5 py-3 font-medium">Project</th>
                  <th className="px-5 py-3 font-medium">Due Date</th>
                  <th className="px-5 py-3 font-medium">Delay</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {overdue.length === 0 ? (
                  <tr>
                    <td colSpan={4} className="px-5 py-8 text-center text-slate-400">
                      All tasks are on schedule!
                    </td>
                  </tr>
                ) : (
                  overdue.slice(0, 6).map((t) => (
                    <tr key={t.taskId} className="hover:bg-slate-50/60">
                      <td className="px-5 py-3 font-medium text-slate-900">{t.title}</td>
                      <td className="px-5 py-3 text-slate-600">{t.projectName}</td>
                      <td className="px-5 py-3 text-slate-500">{new Date(t.dueDate).toLocaleDateString()}</td>
                      <td className="px-5 py-3">
                        <span className="px-2 py-0.5 rounded-full bg-rose-50 text-rose-700 font-medium">
                          +{t.daysOverdue}d
                        </span>
                      </td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>
        </div>
      </div>
    </div>
  );
};

const KpiCard: React.FC<{ title: string; value: string | number; icon: React.ReactNode; accent: string }> = ({
  title,
  value,
  icon,
  accent,
}) => (
  <div className="bg-white rounded-xl border border-slate-200 p-5 flex items-center justify-between">
    <div>
      <p className="text-xs font-medium text-slate-500">{title}</p>
      <p className="text-2xl font-bold text-slate-900 mt-1">{value}</p>
    </div>
    <div className={`h-11 w-11 rounded-xl ${accent} flex items-center justify-center`}>{icon}</div>
  </div>
);
