import { useAuthStore } from '@/store/authStore';
import { useEffect, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { restaurantApi } from '@/api/restaurantApi';
import { tablesApi } from '@/api/tablesApi';
import { StaffLayout } from '@/components/layout/StaffLayout';
import type { TableDto } from '@/types';

function QrPreviewImage({ table }: { table: TableDto }) {
  const [objectUrl, setObjectUrl] = useState<string | null>(null);

  useEffect(() => {
    let active = true;
    let createdUrl: string | null = null;

    tablesApi
      .fetchQrImageBlob(table.id, 'png')
      .then((blob) => {
        if (!active) return;
        createdUrl = URL.createObjectURL(blob);
        setObjectUrl(createdUrl);
      })
      .catch(() => {
        if (active) setObjectUrl(null);
      });

    return () => {
      active = false;
      if (createdUrl) URL.revokeObjectURL(createdUrl);
    };
  }, [table.id, table.qrToken]);

  if (!objectUrl) {
    return (
      <div className="h-28 w-28 rounded-lg bg-slate-100 border border-slate-200 flex items-center justify-center text-[11px] text-slate-400">
        QR preview
      </div>
    );
  }

  return (
    <img
      src={objectUrl}
      alt={`QR code for ${table.label}`}
      className="h-28 w-28 rounded-lg border border-slate-200 bg-white p-1"
    />
  );
}

export function TablesPage() {
  const tenantId = useAuthStore((state) => state.user?.tenantId);
  const queryClient = useQueryClient();
  const [label, setLabel] = useState('');
  const [branchId, setBranchId] = useState('');
  const [error, setError] = useState<string | null>(null);

  const { data: restaurant } = useQuery({
    queryKey: ['current-restaurant', tenantId],
    queryFn: restaurantApi.getCurrent,
  });

  useEffect(() => {
    if (!branchId && restaurant?.branches.length) {
      setBranchId(restaurant.branches[0].id);
    }
  }, [branchId, restaurant]);

  const {
    data: tables,
    isLoading,
    isError,
  } = useQuery({
    queryKey: ['tables'],
    queryFn: () => tablesApi.list(),
  });

  const createMutation = useMutation({
    mutationFn: tablesApi.create,
    onSuccess: () => {
      setLabel('');
      setError(null);
      queryClient.invalidateQueries({ queryKey: ['tables'] });
    },
    onError: () => setError('Failed to create table. Please check your input.'),
  });

  const toggleActiveMutation = useMutation({
    mutationFn: ({ id, nextLabel, isActive }: { id: string; nextLabel: string; isActive: boolean }) =>
      tablesApi.update(id, { label: nextLabel, isActive }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['tables'] }),
  });

  const rotateMutation = useMutation({
    mutationFn: (id: string) => tablesApi.rotateQr(id),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['tables'] }),
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => tablesApi.remove(id),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['tables'] }),
  });

  async function handleDownload(table: TableDto, format: 'png' | 'svg') {
    const blob = await tablesApi.fetchQrImageBlob(table.id, format);
    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = `${table.label.toLowerCase().replace(/[^a-z0-9]+/g, '-')}.${format}`;
    document.body.appendChild(link);
    link.click();
    link.remove();
    URL.revokeObjectURL(url);
  }

  return (
    <StaffLayout>
      <div className="space-y-6">
        <section className="rounded-xl bg-white border border-slate-200 p-6 space-y-4">
          <div>
            <h2 className="text-base font-semibold text-slate-900">Create Dining Table &amp; QR Code</h2>
            <p className="text-sm text-slate-600">
              Each QR code opens the menu for one table. Guests can join for rewards before or after ordering.
            </p>
          </div>

          {error && (
            <div className="rounded-lg bg-red-50 border border-red-200 p-3 text-sm text-red-700">
              {error}
            </div>
          )}

          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (!branchId || !label.trim()) return;
              createMutation.mutate({ restaurantBranchId: branchId, label: label.trim() });
            }}
            className="grid grid-cols-1 sm:grid-cols-3 gap-3 items-end"
          >
            <div>
              <label className="block text-sm font-medium text-slate-700">Branch</label>
              <select
                value={branchId}
                onChange={(e) => setBranchId(e.target.value)}
                className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm bg-white"
              >
                {restaurant?.branches.map((branch) => (
                  <option key={branch.id} value={branch.id}>
                    {branch.name}
                  </option>
                ))}
              </select>
            </div>
            <div>
              <label className="block text-sm font-medium text-slate-700">Table Label</label>
              <input
                type="text"
                required
                maxLength={60}
                placeholder="Table 4 or Patio 2"
                value={label}
                onChange={(e) => setLabel(e.target.value)}
                className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
              />
            </div>
            <button
              type="submit"
              disabled={createMutation.isPending || !branchId}
              className="rounded-lg bg-slate-900 px-4 py-2 text-sm font-medium text-white hover:bg-slate-800 disabled:opacity-50"
            >
              {createMutation.isPending ? 'Adding...' : 'Add Table'}
            </button>
          </form>
        </section>

        <section className="space-y-3">
          <h2 className="text-base font-semibold text-slate-900">Tables</h2>

          {isLoading ? (
            <div className="rounded-xl bg-white border border-slate-200 p-6 text-sm text-slate-600">
              Loading tables...
            </div>
          ) : isError ? (
            <div className="rounded-xl bg-red-50 border border-red-200 p-6 text-sm text-red-700">
              Unable to load tables.
            </div>
          ) : !tables || tables.length === 0 ? (
            <div className="rounded-xl bg-white border border-slate-200 p-8 text-center text-sm text-slate-600">
              No tables configured yet. Add your first table above to generate a scannable QR code.
            </div>
          ) : (
            <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
              {tables.map((table) => (
                <div
                  key={table.id}
                  className="rounded-xl bg-white border border-slate-200 p-5 flex gap-4 items-start justify-between"
                >
                  <div className="space-y-2 min-w-0 flex-1">
                    <div className="flex items-center gap-2">
                      <h3 className="font-semibold text-slate-900">{table.label}</h3>
                      <span
                        className={`rounded-full px-2 py-0.5 text-[11px] font-medium ${
                          table.isActive
                            ? 'bg-emerald-100 text-emerald-800'
                            : 'bg-slate-100 text-slate-600'
                        }`}
                      >
                        {table.isActive ? 'Active' : 'Inactive'}
                      </span>
                    </div>
                    <p className="text-xs text-slate-500">Branch: {table.branchName}</p>
                    <p className="text-xs font-mono text-slate-500 truncate" title={table.scanUrl}>
                      {table.scanUrl}
                    </p>

                    <div className="flex flex-wrap gap-2 pt-2">
                      <button
                        type="button"
                        onClick={() => handleDownload(table, 'png')}
                        className="rounded-lg border border-slate-300 px-2.5 py-1 text-xs font-medium text-slate-700 hover:bg-slate-100"
                      >
                        Download PNG
                      </button>
                      <button
                        type="button"
                        onClick={() => handleDownload(table, 'svg')}
                        className="rounded-lg border border-slate-300 px-2.5 py-1 text-xs font-medium text-slate-700 hover:bg-slate-100"
                      >
                        Download SVG
                      </button>
                      <button
                        type="button"
                        onClick={() => rotateMutation.mutate(table.id)}
                        disabled={rotateMutation.isPending}
                        className="rounded-lg border border-amber-300 bg-amber-50 px-2.5 py-1 text-xs font-medium text-amber-800 hover:bg-amber-100"
                      >
                        Rotate QR
                      </button>
                      <button
                        type="button"
                        onClick={() =>
                          toggleActiveMutation.mutate({
                            id: table.id,
                            nextLabel: table.label,
                            isActive: !table.isActive,
                          })
                        }
                        className="rounded-lg border border-slate-300 px-2.5 py-1 text-xs font-medium text-slate-700 hover:bg-slate-100"
                      >
                        {table.isActive ? 'Deactivate' : 'Activate'}
                      </button>
                      <button
                        type="button"
                        onClick={() => deleteMutation.mutate(table.id)}
                        className="rounded-lg border border-red-200 px-2.5 py-1 text-xs font-medium text-red-600 hover:bg-red-50"
                      >
                        Delete
                      </button>
                    </div>
                  </div>

                  <QrPreviewImage table={table} />
                </div>
              ))}
            </div>
          )}
        </section>
      </div>
    </StaffLayout>
  );
}
