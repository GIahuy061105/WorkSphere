import React, { useEffect, useState } from 'react';
import { Plus, Search, CheckCircle2, Circle, MessageSquare, History, X } from 'lucide-react';
import { apiRequest, ApiError } from '../lib/apiClient';
import { useAuth } from '../context/AuthContext';
import type {
  PagedResult,
  ProjectDto,
  TaskDto,
  TaskHistoryDto,
  TaskPriority,
  WorkTaskStatus,
} from '../types/api';

const COLUMNS: Array<{ status: WorkTaskStatus; title: string; dot: string }> = [
  { status: 1, title: 'To Do', dot: 'bg-slate-400' },
  { status: 2, title: 'In Progress', dot: 'bg-indigo-500' },
  { status: 3, title: 'In Review', dot: 'bg-amber-500' },
  { status: 4, title: 'Done', dot: 'bg-emerald-500' },
];

const PRIORITY_BADGE: Record<TaskPriority, { label: string; cls: string }> = {
  1: { label: 'Low', cls: 'bg-slate-100 text-slate-600' },
  2: { label: 'Medium', cls: 'bg-sky-50 text-sky-700' },
  3: { label: 'High', cls: 'bg-amber-50 text-amber-700' },
  4: { label: 'Urgent', cls: 'bg-rose-50 text-rose-700' },
};

export const TasksPage: React.FC = () => {
  const { hasPermission } = useAuth();
  const [tasks, setTasks] = useState<TaskDto[]>([]);
  const [projects, setProjects] = useState<ProjectDto[]>([]);
  const [search, setSearch] = useState('');
  const [selectedTask, setSelectedTask] = useState<TaskDto | null>(null);
  const [history, setHistory] = useState<TaskHistoryDto[]>([]);
  const [commentText, setCommentText] = useState('');
  const [showCreate, setShowCreate] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const [form, setForm] = useState({
    projectId: '',
    title: '',
    description: '',
    priority: 2 as TaskPriority,
    estimatedHours: 4,
    subtaskTitle: '',
  });

  const loadTasks = async () => {
    try {
      const q = search ? `&search=${encodeURIComponent(search)}` : '';
      const res = await apiRequest<PagedResult<TaskDto>>(`/api/v1/tasks?page=1&pageSize=50${q}`);
      setTasks(res.items);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load tasks');
    }
  };

  const loadProjects = async () => {
    try {
      const res = await apiRequest<PagedResult<ProjectDto>>('/api/v1/projects?page=1&pageSize=50');
      setProjects(res.items);
      if (res.items.length > 0 && !form.projectId) {
        setForm((f) => ({ ...f, projectId: res.items[0].id }));
      }
    } catch {
      // ignore
    }
  };

  useEffect(() => {
    loadTasks();
    loadProjects();
  }, []);

  const openTaskDetail = async (task: TaskDto) => {
    setSelectedTask(task);
    setError(null);
    try {
      const hist = await apiRequest<TaskHistoryDto[]>(`/api/v1/tasks/${task.id}/history`);
      setHistory(hist);
    } catch {
      setHistory([]);
    }
  };

  const changeStatus = async (taskId: string, newStatus: WorkTaskStatus) => {
    setError(null);
    try {
      const updated = await apiRequest<TaskDto>(`/api/v1/tasks/${taskId}/status`, {
        method: 'PATCH',
        body: JSON.stringify({ status: newStatus }),
      });
      setTasks((prev) => prev.map((t) => (t.id === taskId ? updated : t)));
      if (selectedTask?.id === taskId) {
        setSelectedTask(updated);
        const hist = await apiRequest<TaskHistoryDto[]>(`/api/v1/tasks/${taskId}/history`);
        setHistory(hist);
      }
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Cannot update task status');
    }
  };

  const toggleSubtask = async (taskId: string, subtaskId: string) => {
    try {
      await apiRequest(`/api/v1/tasks/${taskId}/subtasks/${subtaskId}/toggle`, { method: 'PATCH' });
      const fresh = await apiRequest<TaskDto>(`/api/v1/tasks/${taskId}`);
      setTasks((prev) => prev.map((t) => (t.id === taskId ? fresh : t)));
      setSelectedTask(fresh);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to toggle subtask');
    }
  };

  const handleAddComment = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!selectedTask || !commentText.trim()) return;
    try {
      await apiRequest(`/api/v1/tasks/${selectedTask.id}/comments`, {
        method: 'POST',
        body: JSON.stringify({ content: commentText }),
      });
      setCommentText('');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to post comment');
    }
  };

  const handleCreateTask = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    try {
      await apiRequest<TaskDto>('/api/v1/tasks', {
        method: 'POST',
        body: JSON.stringify({
          projectId: form.projectId,
          title: form.title,
          description: form.description,
          priority: form.priority,
          estimatedHours: Number(form.estimatedHours),
          subtaskTitles: form.subtaskTitle.trim() ? [form.subtaskTitle.trim()] : [],
        }),
      });
      setShowCreate(false);
      setForm((f) => ({ ...f, title: '', description: '', subtaskTitle: '' }));
      await loadTasks();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to create task');
    }
  };

  return (
    <div className="space-y-5">
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
        <div className="relative max-w-xs w-full">
          <Search className="h-4 w-4 text-slate-400 absolute left-3 top-1/2 -translate-y-1/2" />
          <input
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            onKeyDown={(e) => e.key === 'Enter' && loadTasks()}
            placeholder="Search tasks (press Enter)..."
            className="w-full pl-9 pr-3 py-2 text-xs rounded-lg border border-slate-200 bg-white focus:outline-none focus:ring-2 focus:ring-indigo-500"
          />
        </div>
        {hasPermission('tasks.create') && (
          <button
            onClick={() => setShowCreate(true)}
            className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-lg bg-indigo-600 hover:bg-indigo-700 text-white text-xs font-semibold shadow-sm"
          >
            <Plus className="h-4 w-4" />
            New Task
          </button>
        )}
      </div>

      {error && (
        <div className="p-3 rounded-lg bg-rose-50 border border-rose-200 text-xs font-medium text-rose-700 flex items-center justify-between">
          <span>{error}</span>
          <button onClick={() => setError(null)} className="text-rose-500 hover:text-rose-700">
            <X className="h-4 w-4" />
          </button>
        </div>
      )}

      {/* Kanban Board */}
      <div className="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-4 gap-4">
        {COLUMNS.map((col) => {
          const colTasks = tasks.filter((t) => t.status === col.status);
          return (
            <div key={col.status} className="bg-slate-100/80 rounded-xl p-3 flex flex-col gap-3 min-h-[420px]">
              <div className="flex items-center justify-between px-1">
                <div className="flex items-center gap-2">
                  <span className={`h-2 w-2 rounded-full ${col.dot}`} />
                  <h3 className="text-xs font-semibold text-slate-700 uppercase tracking-wider">{col.title}</h3>
                </div>
                <span className="text-xs font-medium text-slate-500 bg-white px-2 py-0.5 rounded-full border border-slate-200">
                  {colTasks.length}
                </span>
              </div>

              <div className="space-y-2.5">
                {colTasks.map((t) => (
                  <div
                    key={t.id}
                    onClick={() => openTaskDetail(t)}
                    className="bg-white rounded-lg border border-slate-200 p-3.5 hover:border-indigo-300 hover:shadow-sm transition-all cursor-pointer space-y-2"
                  >
                    <div className="flex items-center justify-between gap-2">
                      <span className="text-[10px] font-medium text-slate-400 truncate">{t.projectName}</span>
                      <span className={`text-[10px] font-semibold px-2 py-0.5 rounded-full ${PRIORITY_BADGE[t.priority].cls}`}>
                        {PRIORITY_BADGE[t.priority].label}
                      </span>
                    </div>
                    <p className="text-xs font-semibold text-slate-900 leading-snug">{t.title}</p>
                    {t.subtasks.length > 0 && (
                      <p className="text-[11px] text-slate-500">
                        Subtasks: {t.subtasks.filter((s) => s.isCompleted).length}/{t.subtasks.length}
                      </p>
                    )}
                  </div>
                ))}
              </div>
            </div>
          );
        })}
      </div>

      {/* Create Task Modal */}
      {showCreate && (
        <div className="fixed inset-0 z-50 bg-slate-900/50 flex items-center justify-center p-4">
          <div className="bg-white rounded-2xl max-w-md w-full p-6 shadow-2xl">
            <div className="flex items-center justify-between mb-4">
              <h3 className="text-base font-semibold text-slate-900">Create Task</h3>
              <button onClick={() => setShowCreate(false)} className="text-slate-400 hover:text-slate-600">
                <X className="h-5 w-5" />
              </button>
            </div>
            <form onSubmit={handleCreateTask} className="space-y-3">
              <div>
                <label className="block text-xs font-medium text-slate-700 mb-1">Project</label>
                <select
                  required
                  value={form.projectId}
                  onChange={(e) => setForm({ ...form, projectId: e.target.value })}
                  className="w-full px-3 py-2 text-sm rounded-lg border border-slate-300"
                >
                  {projects.map((p) => (
                    <option key={p.id} value={p.id}>
                      [{p.code}] {p.name}
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label className="block text-xs font-medium text-slate-700 mb-1">Task Title</label>
                <input
                  required
                  value={form.title}
                  onChange={(e) => setForm({ ...form, title: e.target.value })}
                  className="w-full px-3 py-2 text-sm rounded-lg border border-slate-300"
                  placeholder="Implement JWT Refresh Rotation"
                />
              </div>
              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="block text-xs font-medium text-slate-700 mb-1">Priority</label>
                  <select
                    value={form.priority}
                    onChange={(e) => setForm({ ...form, priority: Number(e.target.value) as TaskPriority })}
                    className="w-full px-3 py-2 text-sm rounded-lg border border-slate-300"
                  >
                    <option value={1}>Low</option>
                    <option value={2}>Medium</option>
                    <option value={3}>High</option>
                    <option value={4}>Urgent</option>
                  </select>
                </div>
                <div>
                  <label className="block text-xs font-medium text-slate-700 mb-1">Estimated Hours</label>
                  <input
                    type="number"
                    min={0}
                    value={form.estimatedHours}
                    onChange={(e) => setForm({ ...form, estimatedHours: Number(e.target.value) })}
                    className="w-full px-3 py-2 text-sm rounded-lg border border-slate-300"
                  />
                </div>
              </div>
              <div>
                <label className="block text-xs font-medium text-slate-700 mb-1">Initial Subtask (Optional)</label>
                <input
                  value={form.subtaskTitle}
                  onChange={(e) => setForm({ ...form, subtaskTitle: e.target.value })}
                  className="w-full px-3 py-2 text-sm rounded-lg border border-slate-300"
                  placeholder="Write unit tests"
                />
              </div>
              <div className="pt-2 flex justify-end gap-2">
                <button type="button" onClick={() => setShowCreate(false)} className="px-4 py-2 text-xs text-slate-600">
                  Cancel
                </button>
                <button type="submit" className="px-4 py-2 rounded-lg bg-indigo-600 text-white text-xs font-semibold">
                  Create Task
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Task Detail Modal */}
      {selectedTask && (
        <div className="fixed inset-0 z-50 bg-slate-900/50 flex items-center justify-center p-4">
          <div className="bg-white rounded-2xl max-w-lg w-full p-6 shadow-2xl space-y-4 max-h-[85vh] overflow-y-auto">
            <div className="flex items-start justify-between">
              <div>
                <span className="text-xs font-medium text-indigo-600">{selectedTask.projectName}</span>
                <h3 className="text-lg font-bold text-slate-900">{selectedTask.title}</h3>
              </div>
              <button onClick={() => setSelectedTask(null)} className="text-slate-400 hover:text-slate-600">
                <X className="h-5 w-5" />
              </button>
            </div>

            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1.5">Workflow Status</label>
              <div className="grid grid-cols-4 gap-2">
                {COLUMNS.map((c) => (
                  <button
                    key={c.status}
                    onClick={() => changeStatus(selectedTask.id, c.status)}
                    className={`py-1.5 px-2 rounded-lg text-xs font-medium border transition-colors ${
                      selectedTask.status === c.status
                        ? 'bg-indigo-600 text-white border-indigo-600'
                        : 'bg-white text-slate-700 border-slate-200 hover:bg-slate-50'
                    }`}
                  >
                    {c.title}
                  </button>
                ))}
              </div>
            </div>

            {selectedTask.subtasks.length > 0 && (
              <div>
                <p className="text-xs font-semibold text-slate-700 mb-1.5">Subtasks</p>
                <div className="space-y-1.5">
                  {selectedTask.subtasks.map((s) => (
                    <button
                      key={s.id}
                      onClick={() => toggleSubtask(selectedTask.id, s.id)}
                      className="w-full flex items-center gap-2 p-2 rounded-lg bg-slate-50 hover:bg-slate-100 text-left text-xs"
                    >
                      {s.isCompleted ? (
                        <CheckCircle2 className="h-4 w-4 text-emerald-600 shrink-0" />
                      ) : (
                        <Circle className="h-4 w-4 text-slate-400 shrink-0" />
                      )}
                      <span className={s.isCompleted ? 'line-through text-slate-400' : 'text-slate-800'}>
                        {s.title}
                      </span>
                    </button>
                  ))}
                </div>
              </div>
            )}

            <form onSubmit={handleAddComment} className="space-y-2">
              <label className="text-xs font-semibold text-slate-700 flex items-center gap-1.5">
                <MessageSquare className="h-3.5 w-3.5" /> Add Comment
              </label>
              <div className="flex gap-2">
                <input
                  value={commentText}
                  onChange={(e) => setCommentText(e.target.value)}
                  placeholder="Write a comment..."
                  className="flex-1 px-3 py-1.5 text-xs rounded-lg border border-slate-300"
                />
                <button type="submit" className="px-3 py-1.5 rounded-lg bg-slate-900 text-white text-xs font-medium">
                  Post
                </button>
              </div>
            </form>

            {history.length > 0 && (
              <div>
                <p className="text-xs font-semibold text-slate-700 mb-1.5 flex items-center gap-1.5">
                  <History className="h-3.5 w-3.5" /> Change History
                </p>
                <div className="space-y-1 max-h-32 overflow-y-auto text-[11px] text-slate-600">
                  {history.map((h) => (
                    <div key={h.id} className="p-2 rounded bg-slate-50">
                      <span className="font-semibold text-slate-800">{h.changedByName}</span> changed{' '}
                      <span className="font-mono">{h.fieldName}</span>: {h.oldValue ?? '—'} → {h.newValue ?? '—'}
                    </div>
                  ))}
                </div>
              </div>
            )}
          </div>
        </div>
      )}
    </div>
  );
};
