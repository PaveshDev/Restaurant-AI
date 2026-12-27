import { useConfirmation } from '@/components/ui/useConfirmation';
import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { StaffLayout } from '@/components/layout/StaffLayout';
import { apiClient as api } from '@/api/client';
import { useAuthStore } from '@/store/authStore';
import { action, field, panel } from '../orders/orderClient';
import { download, problem } from './requests';

function staffRole(value: string) {
  const [role, serviceArea] = value.split('/');
  return { role, serviceArea };
}

type Member = { serviceArea?: string | null; id: string; email: string; role: string; lastLoginAtUtc?: string; isActive: boolean };
type Plan = {
  id: string;
  name: string;
  monthlySmsLimit: number;
  monthlyEmailLimit: number;
  monthlyAiMessageLimit: number;
};
type Tenant = {
  id: string;
  name: string;
  status: string;
  customers: number;
  messages: number;
  ai: number;
  failed: number;
};
type PlatformData = {
  failedJobs: number;
  tenants: Tenant[];
  plans: Plan[];
  audit: { id: string; createdAtUtc: string; target: string; details: string }[];
};
type Detail = {
  smsQuota: number | null;
  emailQuota: number | null;
  aiQuota: number | null;
  plan: string;
};

function RoleOptions() {
  return (
    <>
      <option value="RestaurantStaff">Waiter ? All areas</option>
      {['Dining', 'Garden', 'Terrace', 'Window'].map(area => (
        <option key={area} value={'RestaurantStaff/' + area}>Waiter ? {area}</option>
      ))}
      <option value="Kitchen">Kitchen staff</option>
      <option value="Cashier">Cashier</option>
      <option value="RestaurantManager">Manager</option>
    </>
  );
}

export function Staff() {
  const { ask, dialog } = useConfirmation();
  const [invite, setInvite] = useState(false);
  const create = useMutation({
    mutationFn: async (element: HTMLFormElement) => {
      const form = new FormData(element);
      const result = await api.post<{url?: string}>('/staff', {
        email: form.get('email'), ...staffRole(String(form.get('role'))), password: form.get('password') ?? undefined,
      });
      element.reset();
      await list.refetch();
      return result.data;
    },
  });
  const tenant = useAuthStore((s) => s.user?.tenantId);
  const list = useQuery({
    queryKey: ['team', tenant],
    queryFn: async () => (await api.get<Member[]>('/staff')).data,
  });
  const change = useMutation({
    mutationFn: async (member: Member) => {
      await api.patch('/staff/' + member.id, { email: member.email, ...staffRole(member.role) });
      await list.refetch();
    },
  });
  return (
    <StaffLayout>
      {dialog}
      <div className="space-y-4">
        <h1 className="text-xl font-semibold">Staff accounts</h1>
        <form
          className={panel}
          onSubmit={(e) => {
            e.preventDefault();
            create.mutate(e.currentTarget);
          }}
        >
          <h2 className="font-semibold">Add a team member</h2>
          <p className="text-sm text-slate-600">Everyone signs in at /login. Share access privately. Their role determines which tools they see.</p>
          <div className="team-form team-create">
            <label className="grow">
              Work email
              <input name="email" autoComplete="off" required className={field} type="email" />
            </label>
            <label>
              Role
              <select className={field} name="role">
                <RoleOptions />
              </select>
            </label>
            <label>
              Account setup
              <select className={field} value={invite ? 'invite' : 'direct'} onChange={(e) => {setInvite(e.target.value === 'invite'); create.reset();}} disabled={create.isPending}>
                <option value="direct">Set password</option>
                <option value="invite">One-time link</option>
              </select>
            </label>
            {!invite && <label>
              Password
              <input className={field} name="password" type="password" placeholder="12 to 128 characters" autoComplete="new-password" required minLength={12} maxLength={128} />
            </label>}
          </div>
          <button className={action} disabled={create.isPending}>
            {create.isPending ? 'Creating...' : invite ? 'Create setup link' : 'Create account'}
          </button>
          {create.isError && <p role="alert">{problem(create.error)}</p>}
          {create.isSuccess && !create.data.url && <p role="status">Account created. They can sign in now.</p>}
          {create.data?.url && (
            <label className="block">
              Send this one-time link privately. It expires in 24 hours.
              <input
                className={field}
                value={create.data.url}
                readOnly
                onFocus={(e) => e.target.select()}
              />
            </label>
          )}
        </form>
        {(list.isError || change.isError) && (
          <p role="alert">{problem(list.error ?? change.error)}</p>
        )}
        {list.isLoading && <p>Loading team…</p>}
        {list.data && <h2 className="pt-3 text-lg font-semibold">Team members ({list.data.length})</h2>}
        {list.data?.length === 0 && <p className="staff-blank">No staff accounts yet.</p>}
        {list.data?.map((m) => (
          <div className={panel + ' staff-member'} key={m.id}>
            <div className="grow break-all"><strong>{m.email}</strong>
              <p className="text-sm text-slate-600">{m.lastLoginAtUtc ? 'Last sign-in ' + new Date(m.lastLoginAtUtc).toLocaleString() : 'No sign-ins yet'}</p>
            </div>
            {m.isActive ? (
              <select
                aria-label={'Role for ' + m.email}
                className={field}
                value={m.serviceArea ? m.role + '/' + m.serviceArea : m.role}
                disabled={change.isPending}
                onChange={(e) => change.mutate({ ...m, role: e.target.value })}
              >
                <RoleOptions />
              </select>
            ) : (
              <span>Inactive or invited</span>
            )}
            <button
              className="underline"
              disabled={change.isPending}
              onClick={async () => {
                if (await ask({
                  title: 'Deactivate staff member?',
                  message: 'This disables account access and cancels outstanding invitation links.',
                  details: [['Account', m.email]], danger: true, action: 'Deactivate',
                }))
                  change.mutate({ ...m, role: 'Inactive' });
              }}
            >
              Deactivate
            </button>
          </div>
        ))}
      </div>
    </StaffLayout>
  );
}

export function Insights() {
  const tenant = useAuthStore((s) => s.user?.tenantId);
  const date = (days: number) => new Date(Date.now() - days * 86400000).toLocaleDateString('sv-SE');
  const [from, setFrom] = useState(date(29));
  const [to, setTo] = useState(date(0));
  const url = '/insights?from=' + from + '&to=' + to;
  const report = useQuery({
    queryKey: [tenant, url],
    queryFn: async () =>
      (await api.get<{ timeZoneId: string; data: Record<string, number> }>(url)).data,
    enabled: !!from && !!to,
    retry: false,
  });
  const csv = useMutation({
    mutationFn: () => download(url + '&csv=true', 'restaurant-report.csv'),
  });
  return (
    <StaffLayout>
      <div className="space-y-4">
        <h2 className="text-xl font-semibold">Analytics</h2>
        <div className="flex flex-wrap items-end gap-4 text-sm">
          <label>
            From
            <input
              className={field}
              type="date"
              value={from}
              max={to}
              onChange={(e) => setFrom(e.target.value)}
            />
          </label>
          <label>
            Through
            <input
              className={field}
              type="date"
              value={to}
              min={from}
              onChange={(e) => setTo(e.target.value)}
            />
          </label>
          <button
            className={action}
            disabled={!report.data || csv.isPending}
            onClick={() => csv.mutate()}
          >
            Export CSV
          </button>
        </div>
        {report.isLoading && <p>Calculating…</p>}
        {(report.isError || csv.isError) && (
          <p role="alert">{problem(report.error ?? csv.error)}</p>
        )}
        {report.data && (
          <>
            <p className="text-sm text-slate-600">
              Restaurant time · {report.data.timeZoneId}. Attributed redemptions followed a birthday
              or expiry message. Other factors may have contributed.
            </p>
            <dl className="grid gap-x-8 rounded-lg border border-slate-200 bg-white px-4 md:grid-cols-2">
              {Object.entries(report.data.data).map(([k, v]) => (
                <div
                  key={k}
                  className="flex items-center justify-between gap-3 border-b border-slate-100 py-3"
                >
                  <dt className="text-sm">{k}</dt>
                  <dd className="font-semibold tabular-nums">{v.toLocaleString()}</dd>
                </div>
              ))}
            </dl>
          </>
        )}
      </div>
    </StaffLayout>
  );
}

export function Platform() {
  const [selected, select] = useState('');
  const client = useQueryClient();
  const list = useQuery({
    queryKey: ['platform'],
    queryFn: async () => (await api.get<PlatformData>('/platform')).data,
  });
  const detail = useQuery({
    queryKey: ['platform', selected],
    queryFn: async () => (await api.get<Detail>('/platform/' + selected)).data,
    enabled: !!selected,
  });
  const save = useMutation({
    mutationFn: async (form: FormData) => {
      await api.put('/platform/' + selected, {
        plan: form.get('plan'),
        sms: Number(form.get('sms')),
        email: Number(form.get('email')),
        ai: Number(form.get('ai')),
        suspended: form.has('suspended'),
      });
      await client.invalidateQueries({ queryKey: ['platform'] });
    },
  });
  const tenant = list.data?.tenants.find((t) => t.id === selected);
  const plan = list.data?.plans.find((p) => p.id === detail.data?.plan) ?? list.data?.plans[0];
  return (
    <StaffLayout>
      <div className="space-y-4">
      <h2 className="text-xl font-semibold">Platform administration</h2>
      {list.data && <p>Failed background jobs · {list.data.failedJobs}</p>}
        {(list.isError || detail.isError || save.isError) && (
          <p role="alert">{problem(list.error ?? detail.error ?? save.error)}</p>
        )}
        {list.isLoading && <p>Loading restaurants…</p>}
        {list.data && (
          <div className="grid gap-4 md:grid-cols-2">
            <section className={panel}>
              <h3 className="font-semibold">Restaurants</h3>
              {list.data.tenants.map((t) => (
                <button
                  key={t.id}
                  className="block w-full border-t py-3 text-left text-sm hover:bg-slate-50"
                  onClick={() => {
                    select(t.id);
                    save.reset();
                  }}
                >
                  <strong>{t.name}</strong> · {t.status}
                  <br />
                  {t.customers} customers · {t.ai} AI requests · {t.messages} messages · {t.failed}{' '}
                  failed or uncertain
                </button>
              ))}
            </section>
            {tenant && detail.data && plan && (
              <form
                key={selected}
                className={panel}
                onSubmit={(e) => {
                  e.preventDefault();
                  save.mutate(new FormData(e.currentTarget));
                }}
              >
                <h3 className="font-semibold">{tenant.name}</h3>
                <label className="block">
                  Plan
                  <select className={field} name="plan" defaultValue={plan.id}>
                    {list.data.plans.map((p) => (
                      <option value={p.id} key={p.id}>
                        {p.name}
                      </option>
                    ))}
                  </select>
                </label>
                {Object.entries({
                  sms: detail.data.smsQuota ?? plan.monthlySmsLimit,
                  email: detail.data.emailQuota ?? plan.monthlyEmailLimit,
                  ai: detail.data.aiQuota ?? plan.monthlyAiMessageLimit,
                }).map(([k, v]) => (
                  <label className="block" key={k}>
                    Monthly {k.toUpperCase()} quota
                    <input
                      className={field}
                      type="number"
                      min="0"
                      name={k}
                      required
                      defaultValue={v}
                    />
                  </label>
                ))}
                <label className="block">
                  <input
                    type="checkbox"
                    name="suspended"
                    defaultChecked={tenant.status === 'Suspended'}
                  />{' '}
                  Suspend restaurant access
                </label>
                <button className={action} disabled={save.isPending}>
                  Apply changes
                </button>
                {save.isSuccess && <p role="status">Saved</p>}
              </form>
            )}
          </div>
        )}
        <h3 className="font-semibold">Admin activity</h3>
        {list.data?.audit.map((x) => (
          <p key={x.id} className="break-words text-sm">
            {new Date(x.createdAtUtc).toLocaleString()} ·{' '}
            {list.data.tenants.find((t) => t.id === x.target)?.name} · {x.details}
          </p>
        ))}
      </div>
    </StaffLayout>
  );
}
