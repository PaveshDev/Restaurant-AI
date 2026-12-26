import { ServiceOverview } from '../dining/ServiceOverview';
import { useAuthStore } from '@/store/authStore';
import { PhotoPicker } from '../menu/PhotoPicker';
import { useEffect, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { restaurantApi } from '@/api/restaurantApi';
import { StaffLayout } from '@/components/layout/StaffLayout';

export function RestaurantDashboardPage() {
  const queryClient = useQueryClient();
  const user = useAuthStore((state) => state.user);
  const owner = user?.role === 'RestaurantOwner';
  const manager = owner || user?.role === 'RestaurantManager';

  const { data: restaurant, isError, refetch } = useQuery({
    queryKey: ['current-restaurant', user?.tenantId],
    queryFn: restaurantApi.getCurrent,
  });

  const [logo, setLogo] = useState('');
  const [uploading, setUploading] = useState(false);
  const [reviewUrl, setReviewUrl] = useState('');
  const [name, setName] = useState('');
  const [cuisineType, setCuisineType] = useState('');
  const [defaultCountryCode, setDefaultCountryCode] = useState('LK');
  const [welcomeDealTitle, setWelcomeDealTitle] = useState('');
  const [welcomeDealValidDays, setWelcomeDealValidDays] = useState(14);
  const [birthdayLeadDays, setBirthdayLeadDays] = useState(7);
  const [rewardReminderDaysBeforeExpiry, setRewardReminderDaysBeforeExpiry] = useState(7);

  useEffect(() => {
    if (restaurant) {
      setLogo(restaurant.logoUrl ?? '');
      setReviewUrl(restaurant.googleReviewUrl ?? '');
      setName(restaurant.name);
      setCuisineType(restaurant.cuisineType ?? '');
      setDefaultCountryCode(restaurant.defaultCountryCode ?? 'LK');
      setWelcomeDealTitle(restaurant.welcomeDealTitle);
      setWelcomeDealValidDays(restaurant.welcomeDealValidDays);
      setBirthdayLeadDays(restaurant.birthdayLeadDays);
      setRewardReminderDaysBeforeExpiry(restaurant.rewardReminderDaysBeforeExpiry);
    }
  }, [restaurant]);

  const profileMutation = useMutation({
    mutationFn: restaurantApi.updateProfile,
    onSuccess: (updated) => {
      queryClient.setQueryData(['current-restaurant', user?.tenantId], updated);
    },
  });

  const mutation = useMutation({
    mutationFn: restaurantApi.updateAutomationDefaults,
    onSuccess: (updated) => {
      queryClient.setQueryData(['current-restaurant', user?.tenantId], updated);
    },
  });

  return (
    <StaffLayout>
      <div className="staff-overview">
        <ServiceOverview />
        {isError && <p role="alert">Could not load restaurant settings. <button className="underline" onClick={() => refetch()}>Retry</button></p>}
        {restaurant && manager && (
          <section className="service-settings">
            <h2>Restaurant settings</h2>
            {owner && (
              <details>
                <summary>Restaurant profile</summary>
                <form
                  onSubmit={(e) => {
                    e.preventDefault();
                    profileMutation.mutate({
                      name,
                      description: restaurant?.description ?? null,
                      cuisineType: cuisineType || null,
                      logoUrl: logo || null,
                      googleReviewUrl: reviewUrl.trim() || null,
                      defaultCountryCode,
                    });
                  }}
                  className="grid grid-cols-1 sm:grid-cols-3 gap-4"
                >
                  <div className="sm:col-span-3">
                    <PhotoPicker value={logo} change={setLogo} busy={setUploading} logo />
                  </div>
                  <div>
                    <label htmlFor="name" className="block text-sm font-medium text-slate-700">Restaurant name</label>
                    <input id="name"
                      value={name}
                      onChange={(e) => setName(e.target.value)}
                      required
                      className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                    />
                  </div>
                  <div>
                    <label htmlFor="cuisineType" className="block text-sm font-medium text-slate-700">Cuisine type</label>
                    <input id="cuisineType"
                      value={cuisineType}
                      onChange={(e) => setCuisineType(e.target.value)}
                      className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                    />
                  </div>
                  <div>
                    <label htmlFor="defaultCountryCode" className="block text-sm font-medium text-slate-700">
                      Phone country code (ISO)
                    </label>
                    <input id="defaultCountryCode"
                      value={defaultCountryCode}
                      onChange={(e) => setDefaultCountryCode(e.target.value.toUpperCase())}
                      maxLength={8}
                      placeholder="LK, GB, IN"
                      className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm uppercase"
                    />
                  </div>
                  {profileMutation.isError && (
                    <p role="alert" className="sm:col-span-3 text-sm text-red-800">
                      Could not save the profile. Check the phone region and HTTPS Google review link.
                    </p>
                  )}
                  <label className="sm:col-span-3 text-sm font-medium">
                    Google review link
                    <input
                      type="url"
                      value={reviewUrl}
                      onChange={(e) => setReviewUrl(e.target.value)}
                      placeholder="https://g.page/r/example/review"
                      maxLength={500}
                      pattern="https://.*"
                      className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2"
                    />
                  </label>
                  <div className="sm:col-span-3">
                    <button
                      type="submit"
                      disabled={uploading || profileMutation.isPending}
                      className="rounded-lg bg-slate-900 px-4 py-2 text-sm font-medium text-white hover:bg-slate-800"
                    >
                      {profileMutation.isPending ? 'Saving...' : 'Save profile'}
                    </button>
                    {profileMutation.isSuccess && (
                      <span className="ml-3 text-sm text-emerald-700">Saved.</span>
                    )}
                  </div>
                </form>
              </details>
            )}
            <details>
              <summary>Welcome offer &amp; reminders</summary>
              <form
                onSubmit={(e) => {
                  e.preventDefault();
                  mutation.mutate({
                    welcomeDealTitle,
                    welcomeDealValidDays,
                    birthdayLeadDays,
                    rewardReminderDaysBeforeExpiry,
                  });
                }}
                className="grid grid-cols-1 sm:grid-cols-2 gap-4"
              >
                <div className="sm:col-span-2">
                  <label htmlFor="welcomeDealTitle" className="block text-sm font-medium text-slate-700">Welcome offer</label>
                  <input id="welcomeDealTitle"
                    value={welcomeDealTitle}
                    onChange={(e) => setWelcomeDealTitle(e.target.value)}
                    className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                  />
                </div>
                <div>
                  <label htmlFor="welcomeDealValidDays" className="block text-sm font-medium text-slate-700">
                    Reward validity (days)
                  </label>
                  <input id="welcomeDealValidDays"
                    type="number"
                    min={1}
                    value={welcomeDealValidDays}
                    onChange={(e) => setWelcomeDealValidDays(Number(e.target.value))}
                    className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                  />
                </div>
                <div>
                  <label htmlFor="birthdayLeadDays" className="block text-sm font-medium text-slate-700">
                    Days before birthday
                  </label>
                  <input id="birthdayLeadDays"
                    type="number"
                    min={0}
                    value={birthdayLeadDays}
                    onChange={(e) => setBirthdayLeadDays(Number(e.target.value))}
                    className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                  />
                </div>
                <div>
                  <label htmlFor="rewardReminderDaysBeforeExpiry" className="block text-sm font-medium text-slate-700">
                    Days before reward expires
                  </label>
                  <input id="rewardReminderDaysBeforeExpiry"
                    type="number"
                    min={0}
                    value={rewardReminderDaysBeforeExpiry}
                    onChange={(e) => setRewardReminderDaysBeforeExpiry(Number(e.target.value))}
                    className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                  />
                </div>
                <div className="sm:col-span-2">
                  <button
                    type="submit"
                    disabled={mutation.isPending}
                    className="rounded-lg bg-slate-900 px-4 py-2 text-sm font-medium text-white hover:bg-slate-800"
                  >
                    {mutation.isPending ? 'Saving...' : 'Save reminders'}
                  </button>
                  {mutation.isSuccess && <span className="ml-3 text-sm text-emerald-700">Saved.</span>}
                </div>
              </form>
            </details>
            <details>
              <summary>Branches</summary>
              <ul className="divide-y divide-slate-200">
                {restaurant?.branches.map((branch) => (
                  <li key={branch.id} className="py-3 flex justify-between text-sm">
                    <div>
                      <p className="font-medium text-slate-900">{branch.name}</p>
                      <p className="text-slate-600">
                        {branch.address}, {branch.city}
                      </p>
                    </div>
                    <span className="text-xs font-medium text-emerald-700">
                      {branch.isActive ? 'Active' : 'Inactive'}
                    </span>
                  </li>
                ))}
              </ul>
            </details>
          </section>
        )}
      </div>
    </StaffLayout>
  );
}
