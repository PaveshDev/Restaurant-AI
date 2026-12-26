import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { customersApi } from '@/api/customersApi';
import { StaffLayout } from '@/components/layout/StaffLayout';

export function CustomersPage() {
  const [searchInput, setSearchInput] = useState('');
  const [searchTerm, setSearchTerm] = useState('');
  const [page, setPage] = useState(1);
  const [selectedCustomerId, setSelectedCustomerId] = useState<string | null>(null);
  const pageSize = 15;

  const { data, isLoading, isError } = useQuery({
    queryKey: ['customers', searchTerm, page, pageSize],
    queryFn: () => customersApi.list({ search: searchTerm || undefined, page, pageSize }),
  });

  const { data: detail, isLoading: detailLoading } = useQuery({
    queryKey: ['customer-detail', selectedCustomerId],
    queryFn: () => customersApi.getById(selectedCustomerId!),
    enabled: Boolean(selectedCustomerId),
  });

  const totalPages = data ? Math.max(1, Math.ceil(data.totalCount / data.pageSize)) : 1;

  return (
    <StaffLayout>
      <div className="space-y-6">
        <section className="rounded-xl bg-white border border-slate-200 p-6 space-y-4">
          <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
            <div>
              <h2 className="text-base font-semibold text-slate-900">Captured Customers</h2>
              <p className="text-sm text-slate-600">
                Diners who claimed a QR welcome offer, with consent audit trail and issued codes.
              </p>
            </div>
            <form
              onSubmit={(e) => {
                e.preventDefault();
                setPage(1);
                setSearchTerm(searchInput.trim());
              }}
              className="flex gap-2"
            >
              <input
                type="search"
                value={searchInput}
                onChange={(e) => setSearchInput(e.target.value)}
                placeholder="Search name or phone..."
                className="rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
              />
              <button
                type="submit"
                className="rounded-lg bg-slate-900 px-3 py-1.5 text-sm font-medium text-white hover:bg-slate-800"
              >
                Search
              </button>
            </form>
          </div>

          {isLoading ? (
            <p className="text-sm text-slate-500">Loading customers...</p>
          ) : isError ? (
            <p className="text-sm text-red-600">Unable to load customer records.</p>
          ) : !data || data.items.length === 0 ? (
            <p className="text-sm text-slate-500 py-6 text-center">
              No customers found matching your criteria.
            </p>
          ) : (
            <>
              <div className="overflow-x-auto">
                <table className="w-full text-left text-sm">
                  <thead>
                    <tr className="border-b border-slate-200 text-xs uppercase text-slate-500">
                      <th className="py-2 pr-4">Name</th>
                      <th className="py-2 pr-4">Phone</th>
                      <th className="py-2 pr-4">Email</th>
                      <th className="py-2 pr-4">Marketing Consent</th>
                      <th className="py-2 pr-4">Paid visits</th>
                      <th className="py-2">Last Seen</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-100">
                    {data.items.map((c) => (
                      <tr
                        key={c.id}
                        onClick={() => setSelectedCustomerId(c.id)}
                        className={`cursor-pointer hover:bg-slate-50 ${
                          selectedCustomerId === c.id ? 'bg-slate-50' : ''
                        }`}
                      >
                        <td className="py-2.5 pr-4 font-medium text-slate-900">{c.name}</td>
                        <td className="py-2.5 pr-4 font-mono text-xs text-slate-700">{c.phone}</td>
                        <td className="py-2.5 pr-4 text-slate-600">{c.email ?? '—'}</td>
                        <td className="py-2.5 pr-4">
                          <div className="flex gap-1.5">
                            <span
                              className={`rounded px-1.5 py-0.5 text-[11px] font-medium ${
                                c.hasMarketingSmsConsent
                                  ? 'bg-emerald-100 text-emerald-800'
                                  : 'bg-slate-100 text-slate-500'
                              }`}
                            >
                              SMS: {c.hasMarketingSmsConsent ? 'Yes' : 'No'}
                            </span>
                            <span
                              className={`rounded px-1.5 py-0.5 text-[11px] font-medium ${
                                c.hasMarketingEmailConsent
                                  ? 'bg-emerald-100 text-emerald-800'
                                  : 'bg-slate-100 text-slate-500'
                              }`}
                            >
                              Email: {c.hasMarketingEmailConsent ? 'Yes' : 'No'}
                            </span>
                          </div>
                        </td>
                        <td className="py-2.5 pr-4 text-slate-700">{c.visitCount}</td>
                        <td className="py-2.5 text-xs text-slate-500">
                          {new Date(c.lastSeenAtUtc).toLocaleDateString()}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>

              <div className="flex items-center justify-between pt-2 text-xs text-slate-600">
                <span>
                  Page {data.page} of {totalPages} ({data.totalCount} total)
                </span>
                <div className="flex gap-2">
                  <button
                    type="button"
                    disabled={page <= 1}
                    onClick={() => setPage((p) => p - 1)}
                    className="rounded border border-slate-300 px-2.5 py-1 disabled:opacity-40"
                  >
                    Previous
                  </button>
                  <button
                    type="button"
                    disabled={page >= totalPages}
                    onClick={() => setPage((p) => p + 1)}
                    className="rounded border border-slate-300 px-2.5 py-1 disabled:opacity-40"
                  >
                    Next
                  </button>
                </div>
              </div>
            </>
          )}
        </section>

        {selectedCustomerId && (
          <section className="rounded-xl bg-white border border-slate-200 p-6 space-y-4">
            <div className="flex items-center justify-between">
              <h3 className="text-base font-semibold text-slate-900">Customer Details</h3>
              <button
                type="button"
                onClick={() => setSelectedCustomerId(null)}
                className="text-xs text-slate-500 hover:underline"
              >
                Close
              </button>
            </div>

            {detailLoading || !detail ? (
              <p className="text-sm text-slate-500">Loading customer history...</p>
            ) : (
              <div className="grid grid-cols-1 md:grid-cols-3 gap-6 text-sm">
                <div className="space-y-2">
                  <h4 className="text-xs font-semibold uppercase tracking-wider text-slate-500">
                    Issued Rewards
                  </h4>
                  {detail.rewards.map((r) => (
                    <div key={r.id} className="rounded-lg border border-slate-200 p-3 space-y-1">
                      <p className="font-mono font-bold text-slate-900">{r.code}</p>
                      <p className="text-xs text-slate-700">{r.title}</p>
                      <p className="text-[11px] text-slate-500">
                        {r.status} · Expires {new Date(r.expiresAtUtc).toLocaleDateString()}
                      </p>
                    </div>
                  ))}
                </div>

                <div className="space-y-2">
                  <h4 className="text-xs font-semibold uppercase tracking-wider text-slate-500">
                    Consent History
                  </h4>
                  {detail.consents.map((c) => (
                    <div key={c.id} className="rounded-lg border border-slate-200 p-3 space-y-1 text-xs">
                      <p className="font-medium text-slate-900">
                        {c.consentType}: {c.granted ? 'Granted' : 'Declined'}
                      </p>
                      <p className="text-slate-500">
                        Version {c.consentTextVersion} · {new Date(c.consentedAtUtc).toLocaleString()}
                      </p>
                    </div>
                  ))}
                </div>

                <div className="space-y-2">
                  <h4 className="text-xs font-semibold uppercase tracking-wider text-slate-500">
                    Paid visits
                  </h4>
                  {detail.visits.map((v) => (
                    <div key={v.id} className="rounded-lg border border-slate-200 p-3 text-xs space-y-0.5">
                      <p className="font-medium text-slate-900">
                        {v.branchName} {v.tableLabel ? `· ${v.tableLabel}` : ''}
                      </p>
                      <p className="text-slate-500">
                        {new Date(v.visitedAtUtc).toLocaleString()}
                      </p>
                    </div>
                  ))}
                </div>
              </div>
            )}
          </section>
        )}
      </div>
    </StaffLayout>
  );
}
