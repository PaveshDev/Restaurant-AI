import { useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { useQuery, useMutation } from '@tanstack/react-query';
import { publicApiClient as api } from '@/api/client';
import { action, field, panel } from '../orders/orderClient';
import { problem } from './requests';
import type { Reward } from './Loyalty';

type Offer = {
  name: string;
  friendOffer: string;
  referralDays: number;
  requirePhoneVerification: boolean;
  marketingEmailText: string;
  marketingSmsText: string;
  transactionalText: string;
};
type Wallet = { balance: number; rewards: Reward[]; referral?: string };

export function Guest({ wallet = false }: { wallet?: boolean }) {
  const { token } = useParams();
  const path = '/public/' + (wallet ? 'wallet/' : 'refer/') + token;
  const info = useQuery({
    queryKey: [path],
    queryFn: async () => (await api.get<Offer & Wallet>(path)).data,
    retry: false,
    gcTime: 0,
  });
  const [phone, setPhone] = useState('');
  const [otpConsent, setConsent] = useState(false);
  const otp = useMutation({
    mutationFn: () => api.post(path + '/otp', { phone, consent: otpConsent }),
  });
  const signup = useMutation({
    mutationFn: async (data: FormData) =>
      (
        await api.post<Reward>(path, {
          ...Object.fromEntries(data),
          marketingEmailOptIn: data.has('emailOffers'),
          marketingSmsOptIn: data.has('smsOffers'),
        })
      ).data,
  });
  const share = useMutation({
    mutationFn: async (copy: boolean) => {
      const url = info.data!.referral!;
      if (copy) await navigator.clipboard.writeText(url);
      else await navigator.share({ title: 'Join me for a meal', url });
      return copy ? 'Link copied' : 'Link shared';
    },
  });
  const data = info.data;
  return (
    <main className="mx-auto max-w-lg space-y-4 px-4 py-8">
      {info.isLoading && <p>Loading…</p>}
      {info.isError && <p role="alert">{problem(info.error)}</p>}
      {data && wallet && (
        <>
          <h1 className="text-xl font-semibold">Your wallet</h1>
          <p className="text-3xl font-semibold">{data.balance} points</p>
          {!data.rewards.length && <p>No active rewards.</p>}
          {data.rewards.map((r) => (
            <section key={r.id} className={panel}>
              <h2 className="font-semibold">{r.title}</h2>
              <p className="font-mono text-xl">{r.code}</p>
              <p>Show this code before {new Date(r.expiresAtUtc).toLocaleString()}.</p>
            </section>
          ))}
          {data.referral && (
            <section className={panel}>
              <h2 className="font-semibold">Bring a friend</h2>
              <p>
                Share your link. You’ll unlock a discount after your friend pays or redeems a
                reward.
              </p>
              <input
                className={field}
                aria-label="Referral link"
                readOnly
                value={data.referral}
                onFocus={(e) => e.target.select()}
              />
              <div className="flex gap-3">
                <button className={action} onClick={() => share.mutate(true)}>
                  Copy link
                </button>
                {'share' in navigator && (
                  <button className={action} onClick={() => share.mutate(false)}>
                    Share
                  </button>
                )}
              </div>
              <p role="status">
                {share.isError ? 'Select the link above to copy it manually.' : share.data}
              </p>
            </section>
          )}
        </>
      )}
      {data && !wallet && (
        <>
          <p className="text-sm font-medium">{data.name}</p>
          <h1 className="text-2xl font-semibold">{data.friendOffer}</h1>
          {signup.data ? (
            <section className={panel}>
              <p>Show this code at the till</p>
              <strong className="font-mono text-xl">{signup.data.code}</strong>
              <p>Valid until {new Date(signup.data.expiresAtUtc).toLocaleString()}</p>
            </section>
          ) : (
            <form
              className={panel + ' text-sm'}
              onSubmit={(e) => {
                e.preventDefault();
                signup.mutate(new FormData(e.currentTarget));
              }}
            >
              <p>For new guests · Valid for {data.referralDays} days</p>
              <label className="block">
                Name
                <input className={field} required name="name" autoComplete="name" />
              </label>
              <label className="block">
                Mobile phone
                <input
                  className={field}
                  required
                  type="tel"
                  name="phone"
                  value={phone}
                  onChange={(e) => setPhone(e.target.value)}
                  placeholder="077 123 4567"
                />
              </label>
              {data.requirePhoneVerification && (
                <>
                  <label className="block">
                    <input
                      type="checkbox"
                      checked={otpConsent}
                      onChange={(e) => setConsent(e.target.checked)}
                    />{' '}
                    Text me a verification code
                  </label>
                  <button
                    type="button"
                    className={action}
                    disabled={!otpConsent || otp.isPending}
                    onClick={() => otp.mutate()}
                  >
                    Send code
                  </button>
                  {otp.isError && <p role="alert">{problem(otp.error)}</p>}
                  <label className="block">
                    Verification code
                    <input
                      className={field}
                      name="verificationCode"
                      required
                      autoComplete="one-time-code"
                    />
                  </label>
                </>
              )}
              <label className="block">
                Email
                <input className={field} required type="email" name="email" />
              </label>
              <label className="block">
                Birthday
                <input className={field} required type="date" name="birthday" />
              </label>
              <label className="block">
                <input type="checkbox" name="smsOffers" /> {data.marketingSmsText}
              </label>
              <label className="block">
                <input type="checkbox" name="emailOffers" /> {data.marketingEmailText}
              </label>
              <p>
                {data.transactionalText}{' '}
                <Link to="/privacy" className="underline">
                  Privacy
                </Link>
              </p>
              <button className={action} disabled={signup.isPending}>
                Claim offer
              </button>
              {signup.isError && <p role="alert">{problem(signup.error)}</p>}
            </form>
          )}
        </>
      )}
    </main>
  );
}

export function Access() {
  const { token } = useParams();
  const request = useMutation({
    mutationFn: async (form: FormData) => {
      if (token) await api.post('/staff/access', { token, newPassword: form.get('password') });
      else await api.post('/staff/reset', { email: form.get('email') });
    },
  });
  return (
    <main className="mx-auto max-w-md p-5">
      <form
        className={panel}
        onSubmit={(e) => {
          e.preventDefault();
          request.mutate(new FormData(e.currentTarget));
        }}
      >
        <h1 className="text-xl font-semibold">
          {token ? 'Set your password' : 'Reset your password'}
        </h1>
        {request.isSuccess ? (
          <p role="status">
            {token
              ? 'Password saved. Sign in to continue.'
              : 'If this account is eligible, check your email for a reset link.'}
          </p>
        ) : (
          <>
            {token ? (
              <label className="block">
                New password (12–128 characters)
                <input
                  className={field}
                  required
                  minLength={12}
                  maxLength={128}
                  type="password"
                  name="password"
                  autoComplete="new-password"
                />
              </label>
            ) : (
              <label className="block">
                Account email
                <input className={field} type="email" name="email" required />
              </label>
            )}
            <button className={action} disabled={request.isPending}>
              {token ? 'Save password' : 'Request reset'}
            </button>
            {request.isError && <p role="alert">{problem(request.error)}</p>}
          </>
        )}
        <Link className="block underline" to="/login">
          Back to sign in
        </Link>
      </form>
    </main>
  );
}

export function Privacy() {
  return (
    <main className="mx-auto max-w-2xl space-y-4 p-6">
      <h1 className="text-xl font-semibold">How the restaurant uses your information</h1>
      <p>
        When you claim an offer, the restaurant stores your name, phone number, email and birthday
        to identify repeat visits, issue rewards and manage your loyalty account. Your orders,
        referral activity and feedback can be linked to your profile.
      </p>
      <p>
        SMS and email offers are optional and separate. Birthday treats and reminders use the
        channels you select. Reply STOP to marketing texts or use the unsubscribe link in emails.
        Message and data rates may apply. A requested phone verification code is used to verify your
        number.
      </p>
      <p>
        The restaurant records your choices, the wording shown, time and network address.
        RestaurantAI processes these records for the restaurant. Hosting may use Neon PostgreSQL.
        Brevo handles messaging and Google Gemini can process menu chat requests. Keep private
        details out of chat.
      </p>
      <p>
        Anyone with a wallet link can see its rewards. Ask staff to replace a lost link. Share only
        your referral link.
      </p>
      <p>
        Contact the restaurant manager to request access, correction, withdrawal or deletion. The
        restaurant can remove identifying details while retaining order totals and loyalty records.
        Ask the restaurant for its retention schedule and contact details.
      </p>
    </main>
  );
}
