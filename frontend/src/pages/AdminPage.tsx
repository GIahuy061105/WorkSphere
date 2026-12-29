import React, { useEffect, useState } from 'react';
import { Shield, FileText } from 'lucide-react';
import { apiRequest } from '../lib/apiClient';
import { useAuth } from '../context/AuthContext';
import type { AuditLogDto, PagedResult, RoleDto } from '../types/api';

const AUDIT_ACTION: Record<number, string> = {
  1: 'Login',
  2: 'LoginFailed',
  3: 'Logout',
  4: 'Create',
  5: 'Update',
  6: 'Delete',
  7: 'RoleAssigned',
  8: 'PermissionChanged',
  9: 'PasswordChanged',
  10: 'TokenRevoked',
};

export const AdminPage: React.FC = () => {
  const { hasPermission } = useAuth();
  const [roles, setRoles] = useState<RoleDto[]>([]);
  const [logs, setLogs] = useState<AuditLogDto[]>([]);

  useEffect(() => {
    if (hasPermission('roles.view')) {
      apiRequest<RoleDto[]>('/api/v1/roles').then(setRoles).catch(() => {});
    }
    if (hasPermission('audit_logs.view')) {
      apiRequest<PagedResult<AuditLogDto>>('/api/v1/audit-logs?page=1&pageSize=20')
        .then((res) => setLogs(res.items))
        .catch(() => {});
    }
  }, []);

  return (
    <div className="space-y-6">
      {hasPermission('roles.view') && (
        <div className="bg-white rounded-xl border border-slate-200 p-5">
          <h3 className="text-sm font-semibold text-slate-900 mb-3 flex items-center gap-2">
            <Shield className="h-4 w-4 text-indigo-600" />
            Roles & Permissions Matrix
          </h3>
          <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-3">
            {roles.map((r) => (
              <div key={r.id} className="p-3.5 rounded-lg border border-slate-200 bg-slate-50/50">
                <div className="flex items-center justify-between mb-1">
                  <span className="text-xs font-bold text-slate-900">{r.name}</span>
                  <span className="text-[10px] font-medium text-indigo-600 bg-indigo-50 px-2 py-0.5 rounded-full">
                    {r.permissions.length} perms
                  </span>
                </div>
                <p className="text-[11px] text-slate-500 mb-2">{r.description}</p>
                <div className="flex flex-wrap gap-1">
                  {r.permissions.slice(0, 6).map((p) => (
                    <span key={p} className="text-[10px] font-mono bg-white border border-slate-200 px-1.5 py-0.5 rounded">
                      {p}
                    </span>
                  ))}
                  {r.permissions.length > 6 && (
                    <span className="text-[10px] text-slate-400">+{r.permissions.length - 6} more</span>
                  )}
                </div>
              </div>
            ))}
          </div>
        </div>
      )}

      {hasPermission('audit_logs.view') && (
        <div className="bg-white rounded-xl border border-slate-200 overflow-hidden">
          <div className="px-5 py-4 border-b border-slate-100 flex items-center gap-2">
            <FileText className="h-4 w-4 text-indigo-600" />
            <h3 className="text-sm font-semibold text-slate-900">Append-Only Audit Logs</h3>
          </div>
          <div className="overflow-x-auto">
            <table className="w-full text-left text-xs">
              <thead className="bg-slate-50 text-slate-500 uppercase tracking-wider">
                <tr>
                  <th className="px-5 py-3 font-medium">Time</th>
                  <th className="px-5 py-3 font-medium">Actor</th>
                  <th className="px-5 py-3 font-medium">Action</th>
                  <th className="px-5 py-3 font-medium">Entity</th>
                  <th className="px-5 py-3 font-medium">IP</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {logs.map((l) => (
                  <tr key={l.id} className="hover:bg-slate-50/70">
                    <td className="px-5 py-3 text-slate-500">{new Date(l.createdAt).toLocaleString()}</td>
                    <td className="px-5 py-3 font-medium text-slate-800">{l.userEmail || 'System'}</td>
                    <td className="px-5 py-3">
                      <span className="px-2 py-0.5 rounded-full bg-slate-100 text-slate-700 font-medium">
                        {AUDIT_ACTION[l.action] ?? l.action}
                      </span>
                    </td>
                    <td className="px-5 py-3 font-mono text-slate-600">{l.entityName}</td>
                    <td className="px-5 py-3 text-slate-400">{l.ipAddress || '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </div>
  );
};
