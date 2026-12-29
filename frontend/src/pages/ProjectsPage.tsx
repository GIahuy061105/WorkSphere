import React, { useEffect, useState } from 'react';
import { Plus, Users, CheckSquare, Calendar, DollarSign, X } from 'lucide-react';
import { apiRequest } from '../lib/apiClient';
import { useAuth } from '../context/AuthContext';
import type { PagedResult, ProjectDto, ProjectOverviewDto, ProjectStatus } from '../types/api';

const PROJECT_STATUS: Record<ProjectStatus, { label: string; cls: string }> = {
  1: { label: 'Planning', cls: 'bg-slate-100 text-slate-700' },
  2: { label: 'Active', cls: 'bg-emerald-50 text-emerald-700 border border-emerald-200' },
  3: { label: 'On Hold', cls: 'bg-amber-50 text-amber-700' },
  4: { label: 'Completed', cls: 'bg-indigo-50 text-indigo-700' },
  5: { label: 'Cancelled', cls: 'bg-rose-50 text-rose-700' },
};

export const ProjectsPage: React.FC = () => {
  const { hasPermission } = useAuth();
  const [projects, setProjects] = useState<ProjectDto[]>([]);
  const [overview, setOverview] = useState<ProjectOverviewDto | null>(null);
  const [showCreate, setShowCreate] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const [form, setForm] = useState({
    name: '',
    code: '',
    description: '',
    budget: 10000,
    status: 2 as ProjectStatus,
    createDefaultTask: true,
  });

  const loadProjects = async () => {
    try {
      const res = await apiRequest<PagedResult<ProjectDto>>('/api/v1/projects?page=1&pageSize=30');
      setProjects(res.items);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load projects');
    }
  };

  useEffect(() => {
    loadProjects();
  }, []);

  const openOverview = async (id: string) => {
    try {
      const data = await apiRequest<ProjectOverviewDto>(`/api/v1/projects/${id}/overview`);
      setOverview(data);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load overview');
    }
  };

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    try {
      await apiRequest<ProjectDto>('/api/v1/projects', {
        method: 'POST',
        body: JSON.stringify({
          name: form.name,
          code: form.code,
          description: form.description,
          startDate: new Date().toISOString(),
          endDate: new Date(Date.now() + 30 * 86400000).toISOString(),
          budget: Number(form.budget),
          priority: 2,
          status: form.status,
          createDefaultTask: form.createDefaultTask,
        }),
      });
      setShowCreate(false);
      setForm({ name: '', code: '', description: '', budget: 10000, status: 2, createDefaultTask: true });
      await loadProjects();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to create project');
    }
  };

  return (
    <div className="space-y-5">
      <div className="flex items-center justify-between">
        <div>
          <h2 className="text-base font-semibold text-slate-900">Projects</h2>
          <p className="text-xs text-slate-500">Transactional project workspace & member access control</p>
        </div>
        {hasPermission('projects.create') && (
          <button
            onClick={() => setShowCreate(true)}
            className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-lg bg-indigo-600 hover:bg-indigo-700 text-white text-xs font-semibold shadow-sm"
          >
            <Plus className="h-4 w-4" />
            New Project
          </button>
        )}
      </div>

      {error && (
        <div className="p-3 rounded-lg bg-rose-50 border border-rose-200 text-xs text-rose-700">{error}</div>
      )}

      <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
        {projects.map((p) => (
          <div
            key={p.id}
            onClick={() => openOverview(p.id)}
            className="bg-white rounded-xl border border-slate-200 p-5 hover:border-indigo-300 hover:shadow-md transition-all cursor-pointer flex flex-col justify-between"
          >
            <div>
              <div className="flex items-center justify-between gap-2 mb-2">
                <span className="text-[11px] font-mono font-semibold text-indigo-600 bg-indigo-50 px-2 py-0.5 rounded">
                  {p.code}
                </span>
                <span className={`text-[11px] font-medium px-2 py-0.5 rounded-full ${PROJECT_STATUS[p.status].cls}`}>
                  {PROJECT_STATUS[p.status].label}
                </span>
              </div>
              <h3 className="text-sm font-semibold text-slate-900">{p.name}</h3>
              <p className="text-xs text-slate-500 mt-1 line-clamp-2">{p.description || 'No description provided.'}</p>
            </div>

            <div className="mt-4 pt-3 border-t border-slate-100 flex items-center justify-between text-xs text-slate-500">
              <span className="flex items-center gap-1">
                <Users className="h-3.5 w-3.5" /> {p.memberCount}
              </span>
              <span className="flex items-center gap-1">
                <CheckSquare className="h-3.5 w-3.5" /> {p.taskCount} tasks
              </span>
              <span className="flex items-center gap-1">
                <DollarSign className="h-3.5 w-3.5" /> ${p.budget.toLocaleString()}
              </span>
            </div>
          </div>
        ))}
      </div>

      {/* Create Project Modal */}
      {showCreate && (
        <div className="fixed inset-0 z-50 bg-slate-900/50 flex items-center justify-center p-4">
          <div className="bg-white rounded-2xl max-w-md w-full p-6 shadow-2xl">
            <div className="flex items-center justify-between mb-4">
              <h3 className="text-base font-semibold text-slate-900">Create New Project</h3>
              <button onClick={() => setShowCreate(false)} className="text-slate-400 hover:text-slate-600">
                <X className="h-5 w-5" />
              </button>
            </div>
            <form onSubmit={handleCreate} className="space-y-3">
              <div>
                <label className="block text-xs font-medium text-slate-700 mb-1">Project Name</label>
                <input
                  required
                  value={form.name}
                  onChange={(e) => setForm({ ...form, name: e.target.value })}
                  className="w-full px-3 py-2 text-sm rounded-lg border border-slate-300"
                  placeholder="Enterprise Portal v2"
                />
              </div>
              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="block text-xs font-medium text-slate-700 mb-1">Code</label>
                  <input
                    required
                    value={form.code}
                    onChange={(e) => setForm({ ...form, code: e.target.value })}
                    className="w-full px-3 py-2 text-sm rounded-lg border border-slate-300"
                    placeholder="ENT-02"
                  />
                </div>
                <div>
                  <label className="block text-xs font-medium text-slate-700 mb-1">Budget ($)</label>
                  <input
                    type="number"
                    min={0}
                    value={form.budget}
                    onChange={(e) => setForm({ ...form, budget: Number(e.target.value) })}
                    className="w-full px-3 py-2 text-sm rounded-lg border border-slate-300"
                  />
                </div>
              </div>
              <div>
                <label className="block text-xs font-medium text-slate-700 mb-1">Description</label>
                <textarea
                  rows={2}
                  value={form.description}
                  onChange={(e) => setForm({ ...form, description: e.target.value })}
                  className="w-full px-3 py-2 text-sm rounded-lg border border-slate-300"
                />
              </div>
              <label className="flex items-center gap-2 text-xs text-slate-700">
                <input
                  type="checkbox"
                  checked={form.createDefaultTask}
                  onChange={(e) => setForm({ ...form, createDefaultTask: e.target.checked })}
                  className="rounded border-slate-300 text-indigo-600"
                />
                Create default Kickoff Task in same transaction
              </label>
              <div className="pt-2 flex justify-end gap-2">
                <button
                  type="button"
                  onClick={() => setShowCreate(false)}
                  className="px-4 py-2 rounded-lg text-xs font-medium text-slate-600 hover:bg-slate-100"
                >
                  Cancel
                </button>
                <button
                  type="submit"
                  className="px-4 py-2 rounded-lg bg-indigo-600 hover:bg-indigo-700 text-white text-xs font-semibold"
                >
                  Create Project
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Overview Modal */}
      {overview && (
        <div className="fixed inset-0 z-50 bg-slate-900/50 flex items-center justify-center p-4">
          <div className="bg-white rounded-2xl max-w-lg w-full p-6 shadow-2xl space-y-4">
            <div className="flex items-start justify-between">
              <div>
                <span className="text-xs font-mono font-semibold text-indigo-600">{overview.code}</span>
                <h3 className="text-lg font-bold text-slate-900">{overview.name}</h3>
              </div>
              <button onClick={() => setOverview(null)} className="text-slate-400 hover:text-slate-600">
                <X className="h-5 w-5" />
              </button>
            </div>
            <div className="grid grid-cols-3 gap-3 text-center">
              <div className="p-3 rounded-lg bg-slate-50">
                <p className="text-xs text-slate-500">Completion</p>
                <p className="text-lg font-bold text-indigo-600">{overview.completionPercentage}%</p>
              </div>
              <div className="p-3 rounded-lg bg-slate-50">
                <p className="text-xs text-slate-500">Tasks</p>
                <p className="text-lg font-bold text-slate-900">
                  {overview.completedTasks}/{overview.totalTasks}
                </p>
              </div>
              <div className="p-3 rounded-lg bg-slate-50">
                <p className="text-xs text-slate-500">Overdue</p>
                <p className="text-lg font-bold text-rose-600">{overview.overdueTasks}</p>
              </div>
            </div>
            <div>
              <p className="text-xs font-semibold text-slate-700 mb-2 flex items-center gap-1.5">
                <Calendar className="h-3.5 w-3.5" /> Members ({overview.members.length})
              </p>
              <div className="space-y-1.5 max-h-40 overflow-y-auto">
                {overview.members.map((m) => (
                  <div key={m.userId} className="flex items-center justify-between text-xs p-2 rounded-lg bg-slate-50">
                    <span className="font-medium text-slate-800">{m.fullName}</span>
                    <span className="text-slate-500">{m.email}</span>
                  </div>
                ))}
              </div>
            </div>
          </div>
        </div>
      )}
    </div>
  );
};
