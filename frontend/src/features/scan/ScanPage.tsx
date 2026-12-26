import { useState } from 'react';
import { useMutation, useQuery } from '@tanstack/react-query';
import { useNavigate, useParams } from 'react-router-dom';
import axios from 'axios';
import { publicApiClient } from '@/api/client';
import { publicScanApi } from '@/api/publicScanApi';
import { useScanStore } from '@/store/scanStore';

type Step = 'offer' | 'form' | 'success';

export function ScanPage({ embedded = false }: { embedded?: boolean }) {
  const { qrToken = '' } = useParams<{ qrToken: string }>();
  const navigate = useNavigate();
  const cachedReward = useScanStore((s) => s.claimedRewardsByToken[qrToken]);
  const setClaimedReward = useScanStore((s) => s.setClaimedReward);

  const renew = useMutation({
    mutationFn: async () =>
      (
        await publicApiClient.post<{ pairCode: string }>(
          '/public/scan/' + encodeURIComponent(qrToken) + '/visit-code',
          {},
          {
            withCredentials: true,
            headers: { 'X-Visit-Session': sessionStorage.getItem('visit-' + qrToken) },
          },
        )
      ).data,
    onSuccess: (data) => {
      if (cachedReward) setClaimedReward(qrToken, { ...cachedReward, ...data });
    },
  });

  const [step, setStep] = useState<Step>(cachedReward ? 'success' : embedded ? 'form' : 'offer');
  const [name, setName] = useState('');
  const [phone, setPhone] = useState('');
  const [email, setEmail] = useState('');
  const [birthday, setBirthday] = useState('');
  const [marketingSmsOptIn, setMarketingSmsOptIn] = useState(false);
  const [marketingEmailOptIn, setMarketingEmailOptIn] = useState(false);
  const [clientError, setClientError] = useState<string | null>(null);
  const [copied, setCopied] = useState(false);

  const {
    data: scanInfo,
    isLoading,
    isError,
  } = useQuery({
    queryKey: ['public-scan', qrToken],
    queryFn: () => publicScanApi.getScanInfo(qrToken),
    enabled: Boolean(qrToken),
    retry: false,
  });

  const [verificationCode, setCode] = useState('');
  const otp = useMutation({
    mutationFn: () =>
      publicApiClient.post('/public/scan/' + encodeURIComponent(qrToken) + '/otp', {
        phone: phone.trim(),
        consent: true,
      }),
  });
  const signupMutation = useMutation({
    mutationFn: () =>
      publicScanApi.signup(qrToken, {
        name: name.trim(),
        phone: phone.trim(),
        ...(scanInfo?.requirePhoneVerification ? { verificationCode } : {}),
        email: email.trim(),
        birthday,
        marketingSmsOptIn,
        marketingEmailOptIn,
      }),
    onSuccess: (response) => {
      setClaimedReward(qrToken, response);
      setStep('success');
    },
  });

  function validateForm(): string | null {
    if (name.trim().length < 2) {
      return 'Please enter your name (at least 2 characters).';
    }
    const phoneDigits = phone.replace(/[^\d]/g, '');
    if (phoneDigits.length < 8) {
      return 'Please enter a valid mobile number (for example, 077 123 4567 or +94 77 123 4567).';
    }
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email.trim())) {
      return 'Please enter a valid email address.';
    }
    if (!birthday) {
      return 'Please select your birthday.';
    }
    const birthDate = new Date(`${birthday}T00:00:00Z`);
    const today = new Date();
    if (Number.isNaN(birthDate.getTime()) || birthDate >= today) {
      return 'Birthday must be a valid past date.';
    }
    const age = today.getUTCFullYear() - birthDate.getUTCFullYear();
    if (age < 13 || age > 120) {
      return 'Please enter a valid birthday.';
    }
    return null;
  }

  function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    const validationError = validateForm();
    if (validationError) {
      setClientError(validationError);
      return;
    }
    setClientError(null);
    signupMutation.mutate();
  }

  function getServerErrorMessage(): string | null {
    if (!signupMutation.error) return null;
    if (axios.isAxiosError(signupMutation.error)) {
      if (signupMutation.error.response?.status === 429) {
        return 'Too many attempts. Please wait a minute and try again.';
      }
      const detail = signupMutation.error.response?.data?.detail;
      if (typeof detail === 'string' && detail.length > 0) {
        return detail;
      }
    }
    return 'Unable to claim your offer right now. Please check your details and try again.';
  }

  async function handleCopyCode(code: string) {
    try {
      await navigator.clipboard.writeText(code);
      setCopied(true);
      setTimeout(() => setCopied(false), 2000);
    } catch {
      setCopied(false);
    }
  }

  if (isLoading) {
    return (
      <div className="min-h-screen bg-slate-50 flex items-center justify-center p-6">
        <div className="w-full max-w-md rounded-2xl bg-white border border-slate-200 p-8 text-center text-sm text-slate-600 shadow-sm">
          Loading table welcome offer...
        </div>
      </div>
    );
  }

  if (isError || !scanInfo) {
    return (
      <div className="min-h-screen bg-slate-50 flex items-center justify-center p-6">
        <div className="w-full max-w-md rounded-2xl bg-white border border-slate-200 p-8 text-center space-y-3 shadow-sm">
          <h1 className="text-xl font-semibold text-slate-900">QR Code Not Found</h1>
          <p className="text-sm text-slate-600">
            This table QR link is invalid or no longer active. Please ask a staff member for assistance.
          </p>
        </div>
      </div>
    );
  }

  const rewardResult = cachedReward ?? signupMutation.data;
  const serverError = getServerErrorMessage();
  const menuTarget = `/scan/${encodeURIComponent(qrToken)}/menu`;

  return (
    <div
      className={
        embedded
          ? 'lotus-join'
          : 'min-h-screen bg-gradient-to-b from-amber-50/70 via-white to-slate-50 px-4 py-8 flex items-center justify-center'
      }
    >
      <div
        className={
          embedded
            ? undefined
            : 'w-full max-w-md rounded-2xl bg-white border border-slate-200 shadow-sm overflow-hidden'
        }
      >
        <div hidden={embedded} className="bg-slate-900 text-white px-6 py-5 space-y-1">
          <div className="flex items-center justify-between gap-2">
            <span className="inline-flex items-center rounded-full bg-white/15 px-2.5 py-0.5 text-xs font-medium">
              {scanInfo.tableLabel}
            </span>
            {scanInfo.cuisineType && (
              <span className="text-xs text-slate-300">{scanInfo.cuisineType}</span>
            )}
          </div>
          <div className="flex items-center gap-3 pt-1">
            {scanInfo.logoUrl && (
              <img
                src={scanInfo.logoUrl}
                alt={scanInfo.restaurantName}
                className="h-10 w-10 rounded-lg object-cover bg-white"
              />
            )}
            <div>
              <h1 className="text-xl font-semibold leading-tight">{scanInfo.restaurantName}</h1>
              {scanInfo.description && (
                <p className="text-xs text-slate-300 line-clamp-2 mt-0.5">{scanInfo.description}</p>
              )}
            </div>
          </div>
        </div>

        <div className={embedded ? undefined : 'p-6'}>
          {step === 'offer' && (
            <div className="space-y-6 text-center">
              <div className="rounded-xl bg-amber-50 border border-amber-200 p-5 space-y-2">
                <p className="text-xs font-semibold uppercase tracking-wider text-amber-800">
                  Table Welcome Gift
                </p>
                <h2 className="text-xl font-bold text-slate-900">
                  Would you like {scanInfo.welcomeDealTitle}?
                </h2>
                <p className="text-sm text-slate-600">
                  Claim a unique reward code valid for {scanInfo.welcomeDealValidDays} days. You can also
                  order without registering.
                </p>
              </div>

              <div className="space-y-3">
                <button
                  type="button"
                  onClick={() => setStep('form')}
                  className="w-full rounded-xl bg-slate-900 px-4 py-3 text-sm font-semibold text-white hover:bg-slate-800 transition-colors"
                >
                  Claim my welcome offer
                </button>
                <button
                  type="button"
                  onClick={() => {
                    sessionStorage.removeItem('visit-' + qrToken);
                    navigate(menuTarget);
                  }}
                  className="w-full rounded-xl border border-slate-300 bg-white px-4 py-3 text-sm font-medium text-slate-700 hover:bg-slate-50 transition-colors"
                >
                  No thanks, go straight to menu
                </button>
              </div>
            </div>
          )}

          {step === 'form' && (
            <form onSubmit={handleSubmit} className="space-y-4">
              <div hidden={embedded} className="space-y-1">
                <h2 className="text-lg font-semibold text-slate-900">
                  Claim: {scanInfo.welcomeDealTitle}
                </h2>
                <p className="text-xs text-slate-500">
                  Enter your details below to generate your personal reward code.
                </p>
              </div>

              {(clientError || serverError) && (
                <div
                  role="alert"
                  className="rounded-lg bg-red-50 border border-red-200 p-3 text-sm text-red-700"
                >
                  {clientError ?? serverError}
                </div>
              )}

              <div>
                <label htmlFor="guest-name" className="block text-sm font-medium text-slate-700">
                  Full Name
                </label>
                <input
                  id="guest-name"
                  type="text"
                  required
                  maxLength={120}
                  placeholder="Mary Johnson"
                  value={name}
                  onChange={(e) => setName(e.target.value)}
                  className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>

              <div>
                <label htmlFor="guest-phone" className="block text-sm font-medium text-slate-700">
                  Mobile Phone
                </label>
                <input
                  id="guest-phone"
                  type="tel"
                  required
                  placeholder="077 123 4567"
                  disabled={otp.isPending}
                  value={phone}
                  onChange={(e) => {
                    setPhone(e.target.value);
                    setCode('');
                    otp.reset();
                  }}
                  className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
                {scanInfo.requirePhoneVerification && (
                  <div className="mt-3 space-y-2 text-sm">
                    <p>
                      By requesting a code, you agree to receive a verification SMS. The code expires in
                      five minutes.
                    </p>
                    <button
                      className="underline font-medium disabled:opacity-50"
                      type="button"
                      disabled={otp.isPending || phone.trim().length < 8}
                      onClick={() => {
                        setCode('');
                        otp.mutate();
                      }}
                    >
                      {otp.isPending
                        ? 'Requesting...'
                        : otp.isSuccess
                          ? 'Resend code'
                          : 'Text me a code'}
                    </button>
                    <p role="status">
                      {otp.isSuccess
                        ? 'Check your phone. Wait a minute before requesting another code.'
                        : otp.isError
                          ? 'Unable to send. Check your number and try again later.'
                          : ''}
                    </p>
                    <label className="block">
                      Six-digit code
                      <input
                        required
                        pattern="[0-9]{6}"
                        className="block border rounded-md p-2 w-full"
                        maxLength={6}
                        autoComplete="one-time-code"
                        inputMode="numeric"
                        value={verificationCode}
                        onChange={(e) => setCode(e.target.value)}
                      />
                    </label>
                  </div>
                )}
              </div>

              <div>
                <label htmlFor="guest-email" className="block text-sm font-medium text-slate-700">
                  Email
                </label>
                <input
                  id="guest-email"
                  type="email"
                  required
                  placeholder="mary@example.com"
                  value={email}
                  onChange={(e) => setEmail(e.target.value)}
                  className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>

              <div>
                <label htmlFor="guest-birthday" className="block text-sm font-medium text-slate-700">
                  Birthday
                </label>
                <input
                  id="guest-birthday"
                  type="date"
                  required
                  value={birthday}
                  onChange={(e) => setBirthday(e.target.value)}
                  className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>

              <div className="space-y-3 rounded-xl bg-slate-50 border border-slate-200 p-3.5">
                <p className="text-xs font-medium text-slate-700">
                  Optional Marketing Preferences (not required for your reward)
                </p>

                <label className="flex items-start gap-2.5 text-xs text-slate-600 cursor-pointer">
                  <input
                    type="checkbox"
                    checked={marketingSmsOptIn}
                    onChange={(e) => setMarketingSmsOptIn(e.target.checked)}
                    className="mt-0.5 h-4 w-4 rounded border-slate-300"
                  />
                  <span>{scanInfo.marketingSmsConsentText}</span>
                </label>

                <label className="flex items-start gap-2.5 text-xs text-slate-600 cursor-pointer">
                  <input
                    type="checkbox"
                    checked={marketingEmailOptIn}
                    onChange={(e) => setMarketingEmailOptIn(e.target.checked)}
                    className="mt-0.5 h-4 w-4 rounded border-slate-300"
                  />
                  <span>{scanInfo.marketingEmailConsentText}</span>
                </label>
              </div>

              <p className="text-[11px] leading-relaxed text-slate-500">
                {scanInfo.privacyNoticeText} (Consent version {scanInfo.consentTextVersion}){' '}
                <a className="underline" href="/privacy" target="_blank" rel="noreferrer">
                  Privacy notice
                </a>
              </p>

              <div className="flex gap-2 pt-1">
                <button
                  type="button"
                  hidden={embedded}
                  onClick={() => setStep('offer')}
                  className="rounded-xl border border-slate-300 px-4 py-2.5 text-sm font-medium text-slate-700 hover:bg-slate-50"
                >
                  Back
                </button>
                <button
                  type="submit"
                  disabled={signupMutation.isPending}
                  className="flex-1 rounded-xl bg-slate-900 px-4 py-2.5 text-sm font-semibold text-white hover:bg-slate-800 disabled:opacity-50"
                >
                  {signupMutation.isPending
                    ? 'Generating code...'
                    : embedded
                      ? 'Join for rewards'
                      : 'Unlock Deal & View Menu'}
                </button>
              </div>
            </form>
          )}

          {step === 'success' && rewardResult && (
            <div className="space-y-5 text-center">
              <div className="space-y-1">
                <span
                  className={`inline-flex rounded-full px-3 py-1 text-xs font-semibold ${
                    rewardResult.alreadyClaimed
                      ? 'bg-amber-100 text-amber-800'
                      : 'bg-emerald-100 text-emerald-800'
                  }`}
                >
                  {rewardResult.alreadyClaimed ? 'Already Claimed' : 'Reward Unlocked'}
                </span>
                {!!rewardResult.signupPoints && <p>{rewardResult.signupPoints} signup points added.</p>}
                {rewardResult.pairCode && (
                  <section className="rounded-lg border border-teal-200 bg-teal-50 p-4 text-left text-sm text-teal-950">
                    <h2 className="font-semibold">Already ordered with a waiter?</h2>
                    <p>
                      Show this visit code to your waiter before paying. Confirm your items so the right
                      ticket earns points.
                    </p>
                    <strong className="my-2 block font-mono text-xl tracking-widest">
                      {rewardResult.pairCode}
                    </strong>
                    <p>
                      Valid once for 30 minutes at {scanInfo.tableLabel}. This does not use your welcome
                      reward.
                    </p>
                    <button
                      type="button"
                      className="mt-2 font-semibold underline"
                      disabled={renew.isPending}
                      onClick={() => renew.mutate()}
                    >
                      Replace code for another ticket
                    </button>
                    {renew.isError && (
                      <p role="alert">Visit unavailable. Rescan your table and register again.</p>
                    )}
                    {renew.isSuccess && (
                      <p role="status">New code ready. The previous code has expired.</p>
                    )}
                  </section>
                )}
                <h2 className="text-lg font-bold text-slate-900 pt-1">{rewardResult.rewardTitle}</h2>
                <p className="text-sm text-slate-600">{rewardResult.message}</p>
              </div>

              <div className="rounded-xl border-2 border-dashed border-slate-300 bg-slate-50 p-4 space-y-2">
                <p className="text-xs uppercase tracking-wider text-slate-500">Your Reward Code</p>
                <p className="text-2xl font-mono font-bold tracking-widest text-slate-900">
                  {rewardResult.rewardCode}
                </p>
                <button
                  type="button"
                  onClick={() => handleCopyCode(rewardResult.rewardCode)}
                  className="text-xs font-medium text-slate-700 underline hover:text-slate-900"
                >
                  {copied ? 'Copied!' : 'Copy code'}
                </button>
                <p className="text-xs text-slate-500 pt-1">
                  Valid until {new Date(rewardResult.expiresAtUtc).toLocaleDateString()} · Status:{' '}
                  {rewardResult.status}
                </p>
              </div>

              <button
                type="button"
                onClick={() =>
                  embedded ? document.getElementById('menu')?.scrollIntoView() : navigate(menuTarget)
                }
                className="w-full rounded-xl bg-slate-900 px-4 py-3 text-sm font-semibold text-white hover:bg-slate-800"
              >
                View Menu
              </button>
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
