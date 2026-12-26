import { useState, useEffect } from 'react';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { apiClient } from '@/api/client';
import { StaffLayout } from '@/components/layout/StaffLayout';
import { useAuthStore } from '@/store/authStore';

type Settings = Record<string, string | boolean | number | null>;
type Template = { type: string; channel: string; active: boolean; subject: string; body: string };
type Row = {
  id: string;
  createdAtUtc: string;
  recipient: string;
  status: string;
  reason?: string;
  type: string;
  channel: string;
  segments: number;
  attempts: number;
};
type Usage = { period: string; sms: number; email: number; smsLimit: number; emailLimit: number };
const field =
  'mt-1 block w-full rounded-md border border-slate-300 bg-white p-2 text-sm focus:outline-teal-700';
const button = 'rounded-md bg-slate-900 px-4 py-2 font-medium text-white disabled:opacity-50';
const panel = 'rounded-lg border border-slate-200 bg-white p-4 sm:p-6 space-y-4';
const root = '/notifications';
const templates = '/notification-templates';
const label = (s: string) =>
  s
    .replace(/([a-z])([A-Z])/g, '$1 $2')
    .replace(/^./, (c) => c.toUpperCase())
    .replace('Sms', 'SMS');
function useResource<T>(url: string, params?: Record<string, string | number>) {
  const tenant = useAuthStore((s) => s.user?.tenantId);
  return useQuery({
    queryKey: [url, tenant, params],
    queryFn: async ({ signal }) => (await apiClient.get<T>(url, { params, signal })).data,
  });
}
function UsageMeter() {
  const query = useResource<Usage>(root + '/usage');
  const d = query.data;
  if (!d) return <p role="status">{query.isError ? 'Usage unavailable.' : 'Loading usage...'}</p>;
  return (
    <section className={panel}>
      <h3 className="font-semibold">Monthly usage &middot; {d.period}</h3>
      <div className="grid gap-4 sm:grid-cols-2">
        {(['sms', 'email'] as const).map((k) => {
          const limit = k === 'sms' ? d.smsLimit : d.emailLimit;
          return (
            <label key={k}>
              {k === 'sms' ? 'SMS segments' : 'Emails'}{' '}
              <span className="float-right tabular-nums">
                {d[k]} / {limit}
              </span>
              <progress className="w-full accent-teal-700" max={limit || 1} value={d[k]} />
            </label>
          );
        })}
      </div>
    </section>
  );
}
const options = [
  'welcomeEnabled',
  'reviewEnabled',
  'birthdayEnabled',
  'reminderEnabled',
  'requirePhoneVerification',
];
const inputs = [
  ['timeZoneId', 'Time zone (IANA)'],
  ['smsSender', 'SMS sender (optional)'],
  ['sendHour', 'Daily send hour (0-23)', 0, 23],
  ['reviewDelayMinutes', 'Review delay in minutes', 0, 10080],
  ['quietStart', 'Quiet hours start', 0, 23],
  ['quietEnd', 'Quiet hours end', 0, 23],
  ['weeklyCap', 'Weekly messages per guest', 0, 100],
  ['rewardReminderDaysBeforeExpiry', 'Days before expiry', 0, 365],
  ['birthdayRewardTitle', 'Birthday gift'],
  ['birthdayRewardValidDays', 'Gift validity in days', 1, 365],
  ['birthdayLeadDays', 'Days before birthday', 0, 365],
] as const;
function Preferences({ initial }: { initial: Settings }) {
  const cache = useQueryClient();
  const save = useMutation({
    mutationFn: (s: Settings) => apiClient.put(root + '/settings', s),
    onSuccess: () => cache.invalidateQueries({ queryKey: [root + '/settings'] }),
  });
  return (
    <form
      className={panel}
      onChange={() => save.reset()}
      onSubmit={(e) => {
        e.preventDefault();
        const f = new FormData(e.currentTarget);
        const s = { ...initial };
        for (const k of options) s[k] = f.has(k);
        for (const [k] of inputs)
          s[k] = typeof initial[k] === 'number' ? Number(f.get(k)) : String(f.get(k) || '');
        save.mutate(s);
      }}
    >
      <h3 className="font-semibold">Automations</h3>
      <div className="flex flex-wrap gap-4">
        {options.map((k) => (
          <label key={k}>
            <input type="checkbox" name={k} defaultChecked={!!initial[k]} className="accent-teal-700" />{' '}
            {label(k).replace(' Enabled', '')}
          </label>
        ))}
      </div>
      <p className="text-slate-600">
        Phone verification requires live SMS. Leave it off during dry runs so guests can sign up.
      </p>
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        {inputs.map(([k, title, min, max]) => (
          <label key={k}>
            {title}
            <input
              className={field}
              name={k}
              required={k !== 'smsSender'}
              type={min == null ? 'text' : 'number'}
              min={min}
              max={max}
              maxLength={k === 'smsSender' ? 11 : 100}
              defaultValue={String(initial[k] ?? '')}
            />
          </label>
        ))}
      </div>
      <button className={button} disabled={save.isPending}>
        Save settings
      </button>{' '}
      <span role="status">
        {save.isSuccess ? 'Saved.' : save.isError ? 'Check your time zone, hours and sender name.' : ''}
      </span>
    </form>
  );
}
function Editor({ initial, dry }: { initial: Template; dry: boolean }) {
  const [draft, set] = useState(initial);
  const [sample, update] = useState(initial);
  useEffect(() => {
    const timer = setTimeout(() => update(draft), 300);
    return () => clearTimeout(timer);
  }, [draft]);
  const cache = useQueryClient();
  const preview = useQuery({
    queryKey: [templates, 'preview', useAuthStore((s) => s.user?.tenantId), sample],
    queryFn: async ({ signal }) =>
      (
        await apiClient.post<{ text: string; subject: string; encoding: string; segments: number }>(
          templates + '/preview',
          sample,
          { signal },
        )
      ).data,
    retry: false,
    gcTime: 0,
  });
  const save = useMutation({
    mutationFn: () => apiClient.put(templates, draft),
    onSuccess: () => cache.invalidateQueries({ queryKey: [templates], exact: false }),
  });
  const test = useMutation({
    mutationFn: async (recipient: string) =>
      (
        await apiClient.post<{ status: string; reason?: string }>(templates + '/test-send', {
          type: draft.type,
          channel: draft.channel,
          recipient,
          consent: true,
        })
      ).data,
  });
  const sms = draft.channel === 'Sms';
  return (
    <div className="grid gap-5 md:grid-cols-2">
      <form
        className="space-y-3"
        onChange={() => {
          save.reset();
          test.reset();
        }}
        onSubmit={(e) => {
          e.preventDefault();
          save.mutate();
        }}
      >
        <label>
          <input
            type="checkbox"
            checked={draft.active}
            onChange={(e) => set({ ...draft, active: e.target.checked })}
          />{' '}
          Active
        </label>
        {!sms && (
          <label className="block">
            Subject
            <input
              required
              maxLength={150}
              className={field}
              value={draft.subject}
              onChange={(e) => set({ ...draft, subject: e.target.value })}
            />
          </label>
        )}
        <label className="block">
          Message
          <textarea
            required
            rows={5}
            maxLength={1500}
            className={field}
            value={draft.body}
            onChange={(e) => set({ ...draft, body: e.target.value })}
          />
        </label>
        <p className="text-xs text-slate-600">Insert a field at the end</p>
        <div className="flex flex-wrap gap-2">
          {(draft.type === 'PhoneVerificationCode'
            ? ['restaurantName', 'rewardCode']
            : [
                'restaurantName',
                'customerFirstName',
                'rewardTitle',
                'rewardCode',
                'expiryDate',
                'reviewLink',
                'unsubscribeLink',
              ]
          ).map((k) => (
            <button
              key={k}
              type="button"
              className="rounded bg-slate-100 p-1 text-xs"
              onClick={() => {
                save.reset();
                set({ ...draft, body: draft.body + ' {{' + k + '}}' });
              }}
            >
              {k}
            </button>
          ))}
        </div>
        <button className={button} disabled={save.isPending || sample !== draft || !preview.data}>
          Save template
        </button>{' '}
        <span role="status">
          {save.isSuccess ? 'Saved.' : save.isError ? 'Could not save template.' : ''}
        </span>
      </form>
      <div className="min-w-0 space-y-4">
        <section className="rounded-lg bg-slate-50 p-4 space-y-2 break-words">
          <h3 className="font-semibold">Live preview</h3>
          {preview.data ? (
            <>
              {!sms && <strong>{preview.data.subject}</strong>}
              <p className="whitespace-pre-wrap">{preview.data.text}</p>
              {sms && (
                <p>
                  {preview.data.encoding} &middot; {preview.data.segments} segment(s)
                </p>
              )}
            </>
          ) : (
            <p role="status">
              {preview.isError ? 'Check message length and field names.' : 'Rendering...'}
            </p>
          )}
        </section>
        {draft.type === 'PhoneVerificationCode' ? (
          <p>Use QR signup to test a verification code.</p>
        ) : (
          <form
            className="space-y-3"
            onSubmit={(e) => {
              e.preventDefault();
              test.mutate(String(new FormData(e.currentTarget).get('recipient')).trim());
            }}
          >
            <label>
              Allowlisted test {sms ? 'phone' : 'email'}
              <input className={field} type={sms ? 'tel' : 'email'} name="recipient" required />
            </label>
            <label className="block">
              <input type="checkbox" required /> I consent to this test using the saved template.
            </label>
            <button
              className={button}
              disabled={test.isPending || JSON.stringify(initial) !== JSON.stringify(draft)}
            >
              {dry ? 'Simulate delivery' : 'Send live test'}
            </button>{' '}
            <span role="status">
              {test.isError
                ? 'Check recipient and test limits.'
                : test.data && [test.data.status, test.data.reason].join(' ')}
            </span>
          </form>
        )}
      </div>
    </div>
  );
}
function Library({ dry }: { dry: boolean }) {
  const q = useResource<Template[]>(templates);
  const [index, select] = useState(0);
  const t = q.data?.[index];
  if (!t)
    return (
      <p role="status">
        {q.isError
          ? 'Templates unavailable.'
          : q.isPending
            ? 'Loading templates...'
            : 'No templates available.'}
      </p>
    );
  return (
    <section className={panel}>
      <label className="block max-w-sm">
        Template
        <select className={field} value={index} onChange={(e) => select(Number(e.target.value))}>
          {q.data?.map((v, i) => (
            <option key={i} value={i}>
              {label(v.type)} / {label(v.channel)}
            </option>
          ))}
        </select>
      </label>
      <Editor key={index} initial={t} dry={dry} />
    </section>
  );
}
function History() {
  const [filters, set] = useState<Record<string, string>>({});
  const [page, go] = useState(1);
  const q = useResource<Row[]>(root, { ...filters, page });
  return (
    <section className={panel}>
      <div className="grid gap-3 sm:grid-cols-4">
        {Object.entries({
          type: [
            'WelcomeReward',
            'PointsEarned',
            'ReferralInvitation',
            'ReviewInvitation',
            'BirthdayOffer',
            'RewardExpiryReminder',
            'PhoneVerificationCode',
          ],
          channel: ['Sms', 'Email'],
          status: [
            'Queued',
            'Sending',
            'Sent',
            'Delivered',
            'Failed',
            'Bounced',
            'Unknown',
            'Skipped',
            'DryRun',
            'Unsubscribed',
          ],
          date: [],
        }).map(([k, values]) => {
          const change = (v: string) => {
            set({ ...filters, [k]: v });
            go(1);
          };
          return (
            <label key={k}>
              {label(k)}
              {k === 'date' ? (
                <>
                  {' '}
                  (UTC)
                  <input type="date" className={field} onChange={(e) => change(e.target.value)} />
                </>
              ) : (
                <select className={field} onChange={(e) => change(e.target.value)}>
                  <option value="">All</option>
                  {values.map((v) => (
                    <option key={v} value={v}>
                      {label(v)}
                    </option>
                  ))}
                </select>
              )}
            </label>
          );
        })}
      </div>
      {!q.data?.length ? (
        <p role="status">
          {q.isError ? 'Log unavailable.' : q.isPending ? 'Loading log...' : 'No matching messages.'}
        </p>
      ) : (
        q.data.map((r) => (
          <article
            key={r.id}
            className="border-t pt-3 flex flex-wrap items-center justify-between gap-2"
          >
            <div>
              <strong>{label(r.type)}</strong> &middot; {label(r.channel)} {r.recipient}
              <p className="text-xs text-slate-600">
                {new Date(r.createdAtUtc).toLocaleString()} &middot; Attempts {r.attempts}{' '}
                {r.segments > 0 && ' / Segments ' + r.segments}
              </p>
            </div>
            <div>
              {r.reason?.replaceAll('_', ' ')}{' '}
              <span
                className={
                  'rounded px-2 py-1 text-xs font-semibold ' +
                  (['Delivered', 'Sent'].includes(r.status)
                    ? 'bg-teal-100'
                    : ['Failed', 'Bounced', 'Unknown'].includes(r.status)
                      ? 'bg-red-100'
                      : 'bg-slate-100')
                }
              >
                {label(r.status)}
              </span>
            </div>
          </article>
        ))
      )}
      <div className="flex items-center justify-between">
        <button className={button} disabled={page === 1} onClick={() => go(page - 1)}>
          Previous
        </button>
        Page {page}
        <button className={button} disabled={q.data?.length !== 30} onClick={() => go(page + 1)}>
          Next
        </button>
      </div>
    </section>
  );
}
export function MessagingPage() {
  const [tab, select] = useState('Settings');
  const q = useResource<{ settings: Settings; dryRun: boolean }>(root + '/settings');
  return (
    <StaffLayout>
      <div className="space-y-4 text-sm text-slate-900">
        <h2 className="text-2xl font-semibold">Guest messaging</h2>
        {!q.data ? (
          <p role="status">
            {q.isError
              ? 'Messaging requires owner or manager access. Check your connection and try again.'
              : 'Loading messaging...'}
          </p>
        ) : (
          <>
            {q.data.dryRun && (
              <p
                role="status"
                className="rounded-md border border-amber-300 bg-amber-50 p-3 text-amber-950"
              >
                <strong>DRY-RUN</strong> &middot; Recorded messages stay here. Guests receive no email or
                SMS.
              </p>
            )}
            <UsageMeter />
            <nav aria-label="Messaging" className="flex gap-4 border-b">
              {['Settings', 'Templates', 'Message log'].map((t) => (
                <button
                  key={t}
                  aria-pressed={t === tab}
                  className="py-2 aria-pressed:border-b-2 aria-pressed:border-teal-700 aria-pressed:font-semibold"
                  onClick={() => select(t)}
                >
                  {t}
                </button>
              ))}
            </nav>
            {tab === 'Settings' ? (
              <Preferences initial={q.data.settings} />
            ) : tab === 'Templates' ? (
              <Library dry={q.data.dryRun} />
            ) : (
              <History />
            )}
          </>
        )}
      </div>
    </StaffLayout>
  );
}
