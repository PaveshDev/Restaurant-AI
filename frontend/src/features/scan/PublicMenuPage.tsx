import axios from 'axios';
import { lazy, Suspense, useEffect } from 'react';
import { DishPhoto } from '@/features/menu/DishPhoto';
import { money as formatPrice } from '@/features/orders/orderClient';
import { CartLink, AddDish } from '@/features/orders/Cart';
import { useMemo, useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Link, useLocation, useParams } from 'react-router-dom';
import { publicScanApi } from '@/api/publicScanApi';
import { useScanStore } from '@/store/scanStore';
import type { AllergenType } from '@/types';

const loadLotus = () => import('../lotus/LotusMenu');
const LotusMenu = lazy(async () => ({ default: (await loadLotus()).LotusMenu }));

const ALLERGEN_LABELS: Record<AllergenType, string> = {
  Gluten: 'Gluten',
  Dairy: 'Dairy',
  Eggs: 'Eggs',
  Peanuts: 'Peanuts',
  TreeNuts: 'Tree Nuts',
  Soy: 'Soy',
  Fish: 'Fish',
  Shellfish: 'Shellfish',
  Sesame: 'Sesame',
};

function transient(error: unknown) {
  if (!axios.isAxiosError(error)) return false;
  const status = error.response?.status;
  return status == null || status === 408 || status >= 500;
}
// Only retry idempotent public reads. Invalid and rate-limited codes stop immediately.
const scanOptions = {
  retry: (attempt: number, error: unknown) => attempt < 2 && transient(error),
  retryDelay: (attempt: number) => 1200 * (attempt + 1),
  staleTime: 15000,
};

function MenuStatus({ message, retry }: { message?: string; retry?: () => void }) {
  const [slow, setSlow] = useState(false);
  useEffect(() => {
    const timer = window.setTimeout(() => setSlow(true), 4000);
    return () => window.clearTimeout(timer);
  }, []);
  if (!retry) {
    return (
      <div role="status" className="min-h-screen bg-slate-50 flex items-center justify-center p-6 text-sm text-slate-600">
        {message || (slow ? 'Still connecting to the restaurant. This can take a moment.' : 'Loading digital menu...')}
      </div>
    );
  }
  return (
    <div className="min-h-screen bg-slate-50 flex items-center justify-center p-6">
      <div className="w-full max-w-md rounded-2xl bg-white border border-slate-200 p-8 text-center space-y-2">
        <h1 className="text-xl font-semibold text-slate-900">Menu Unavailable</h1>
        <p role="alert" className="text-sm text-slate-600">{message}</p>
        <button onClick={retry} className="rounded-lg bg-slate-900 px-4 py-3 text-sm font-medium text-white">
          Try again
        </button>
      </div>
    </div>
  );
}

export function PublicMenuPage() {
  const { qrToken = '' } = useParams<{ qrToken: string }>();
  const { state } = useLocation();
  const claimedReward = useScanStore((s) => s.claimedRewardsByToken[qrToken]);
  const [selectedCategoryId, setSelectedCategoryId] = useState<string>('all');
  const [searchQuery, setSearchQuery] = useState('');
  const [excludedAllergens, setExcludedAllergens] = useState<AllergenType[]>([]);

  const {
    data: scanInfo,
    isLoading: loadingScan,
    error: scanError,
    refetch: retryScan,
    failureCount: scanFailures,
    isPaused: scanOffline,
  } = useQuery({
    queryKey: ['public-scan', qrToken],
    queryFn: () => publicScanApi.getScanInfo(qrToken),
    enabled: Boolean(qrToken),
    ...scanOptions,
  });

  const {
    data: menu,
    isLoading,
    error: menuError,
    refetch: retryMenu,
    failureCount: menuFailures,
    isPaused: menuOffline,
  } = useQuery({
    queryKey: ['public-menu', qrToken],
    queryFn: () => publicScanApi.getMenu(qrToken),
    enabled: Boolean(qrToken),
    ...scanOptions,
  });

  useEffect(() => {
    if (scanInfo?.restaurantSlug === 'lotus-grove-colombo' && !menu) void loadLotus().catch(() => {});
  }, [scanInfo?.restaurantSlug, menu]);

  const filteredCategories = useMemo(() => {
    if (!menu) return [];
    const term = searchQuery.trim().toLowerCase();

    return menu.categories
      .filter((c) => selectedCategoryId === 'all' || c.id === selectedCategoryId)
      .map((c) => ({
        ...c,
        items: c.items.filter((item) => {
          const matchesSearch =
            !term ||
            item.name.toLowerCase().includes(term) ||
            (item.description?.toLowerCase().includes(term) ?? false) ||
            item.ingredients.some((i) => i.name.toLowerCase().includes(term));

          const hasExcludedAllergen =
            excludedAllergens.length > 0 &&
            item.allergens.some((a) => excludedAllergens.includes(a.allergen));

          return matchesSearch && !hasExcludedAllergen;
        }),
      }))
      .filter((c) => c.items.length > 0);
  }, [menu, selectedCategoryId, searchQuery, excludedAllergens]);

  function toggleAllergenFilter(allergen: AllergenType) {
    setExcludedAllergens((prev) =>
      prev.includes(allergen) ? prev.filter((a) => a !== allergen) : [...prev, allergen],
    );
  }

  const failures = [scanError, menuError].filter(Boolean);
  const invalid = failures.some((e) => axios.isAxiosError(e) && [404, 410].includes(e.response?.status ?? 0));
  const offline = scanOffline || menuOffline;
  if (!invalid && !offline && (isLoading || loadingScan)) {
    return (
      <MenuStatus
        message={scanFailures || menuFailures ? 'The connection is slow. Trying again…' : undefined}
      />
    );
  }
  if (!menu || !scanInfo || failures.some((e) => !transient(e))) {
    return (
      <MenuStatus
        message={
          invalid
            ? 'This table code is inactive or invalid. Please ask your server for a new code.'
            : offline
              ? 'You appear to be offline. Reconnect to load the menu.'
              : 'We couldn’t reach the restaurant. Check your connection or ask your server for help.'
        }
        retry={() => {
          if (!scanInfo || scanError) void retryScan();
          if (!menu || menuError) void retryMenu();
        }}
      />
    );
  }

  if (scanInfo?.restaurantSlug === 'lotus-grove-colombo') {
    return (
      <Suspense fallback={<MenuStatus />}>
        <LotusMenu
          key={qrToken}
          info={scanInfo}
          menu={menu}
          categories={filteredCategories}
          search={searchQuery}
          onSearch={setSearchQuery}
          labels={ALLERGEN_LABELS}
          excluded={excludedAllergens}
          toggle={toggleAllergenFilter}
          selected={selectedCategoryId}
          onSelect={setSelectedCategoryId}
          reset={() => {
            setExcludedAllergens([]);
            setSearchQuery('');
            setSelectedCategoryId('all');
          }}
          fallback={Boolean(state?.chatFallback)}
          claimed={Boolean(claimedReward)}
        />
      </Suspense>
    );
  }

  return (
    <div className="min-h-screen bg-slate-50 pb-12">
      <header className="bg-slate-900 text-white px-4 py-5 sticky top-0 z-10 shadow-sm">
        <div className="max-w-3xl mx-auto flex flex-wrap items-center gap-3">
          <DishPhoto src={scanInfo?.logoUrl} size={128} className="size-11 rounded-lg object-contain" />
          <div className="mr-auto">
            <h1 className="text-xl font-semibold">{menu.restaurantName}</h1>
            <p className="text-xs text-slate-300">{scanInfo?.tableLabel ?? 'Digital Menu'}</p>
          </div>
          <div className="flex items-center gap-2">
            {scanInfo?.aiAssistantEnabled !== false && (
              <Link
                to={`/scan/${encodeURIComponent(qrToken)}/chat`}
                className="rounded-lg bg-white/15 px-3 py-1.5 text-xs font-medium text-white hover:bg-white/25"
              >
                AI Menu Chat
              </Link>
            )}
            {claimedReward ? (
              <Link
                to={`/scan/${encodeURIComponent(qrToken)}/join`}
                className="rounded-lg bg-emerald-500/20 border border-emerald-400/40 px-3 py-1.5 text-right"
              >
                <p className="text-[10px] uppercase tracking-wider text-emerald-200">
                  Visit &amp; reward codes
                </p>
                <p className="text-xs font-mono font-bold text-white">{claimedReward.rewardCode}</p>
              </Link>
            ) : (
              <Link
                to={`/scan/${encodeURIComponent(qrToken)}/join`}
                className="rounded-lg bg-amber-400 px-3 py-1.5 text-xs font-semibold text-slate-900 hover:bg-amber-300"
              >
                Join for rewards
              </Link>
            )}
          </div>
        </div>
      </header>
      {state?.chatFallback && (
        <p role="status" className="mx-auto max-w-3xl px-4 pt-3 text-sm text-slate-700">
          Menu chat is unavailable. Browse the menu below or ask your server for help.
        </p>
      )}

      <div className="max-w-3xl mx-auto px-4 pt-5 space-y-5">
        <div className="rounded-xl bg-amber-50 border border-amber-200 px-4 py-3 text-xs text-amber-900">
          <strong>Allergen Notice:</strong> {menu.allergenDisclaimer}
        </div>

        <div className="space-y-3">
          <input
            type="search"
            value={searchQuery}
            onChange={(e) => setSearchQuery(e.target.value)}
            placeholder="Search dishes or ingredients..."
            className="w-full rounded-xl border border-slate-300 bg-white px-4 py-2.5 text-sm shadow-xs"
          />

          <div className="flex gap-2 overflow-x-auto pb-1">
            <button
              type="button"
              onClick={() => setSelectedCategoryId('all')}
              className={`rounded-full px-3.5 py-1.5 text-xs font-medium whitespace-nowrap ${
                selectedCategoryId === 'all'
                  ? 'bg-slate-900 text-white'
                  : 'bg-white border border-slate-300 text-slate-700'
              }`}
            >
              All Categories
            </button>
            {menu.categories.map((cat) => (
              <button
                key={cat.id}
                type="button"
                onClick={() => setSelectedCategoryId(cat.id)}
                className={`rounded-full px-3.5 py-1.5 text-xs font-medium whitespace-nowrap ${
                  selectedCategoryId === cat.id
                    ? 'bg-slate-900 text-white'
                    : 'bg-white border border-slate-300 text-slate-700'
                }`}
              >
                {cat.name}
              </button>
            ))}
          </div>

          <div className="flex flex-wrap items-center gap-1.5">
            <span className="text-xs text-slate-500 mr-1">Exclude allergens:</span>
            {(Object.keys(ALLERGEN_LABELS) as AllergenType[]).map((allergen) => {
              const active = excludedAllergens.includes(allergen);
              return (
                <button
                  key={allergen}
                  type="button"
                  onClick={() => toggleAllergenFilter(allergen)}
                  className={`rounded-md px-2 py-1 text-[11px] font-medium border transition-colors ${
                    active
                      ? 'bg-red-600 border-red-600 text-white'
                      : 'bg-white border-slate-200 text-slate-600 hover:bg-slate-100'
                  }`}
                >
                  No {ALLERGEN_LABELS[allergen]}
                </button>
              );
            })}
          </div>
        </div>

        {filteredCategories.length === 0 ? (
          <div className="rounded-xl bg-white border border-slate-200 p-8 text-center text-sm text-slate-600">
            No menu items match your current filters.
          </div>
        ) : (
          <div className="space-y-8">
            {filteredCategories.map((category) => (
              <section key={category.id} className="space-y-3">
                <div>
                  <h2 className="text-lg font-bold text-slate-900">{category.name}</h2>
                  {category.description && <p className="text-xs text-slate-600">{category.description}</p>}
                </div>

                <div className="grid grid-cols-1 gap-3">
                  {category.items.map((item) => (
                    <article
                      key={item.id}
                      className="rounded-xl bg-white border border-slate-200 p-3 sm:p-4 flex flex-col sm:flex-row gap-3 sm:gap-4 shadow-xs"
                    >
                      <DishPhoto
                        src={item.imageUrl}
                        name={item.name}
                        size={512}
                        className="w-full aspect-square max-w-96 self-center rounded-lg sm:size-36"
                      />
                      <div className="flex-1 min-w-0 space-y-2">
                        <div className="flex flex-wrap items-start justify-between gap-2">
                          <h3 className="font-semibold text-slate-900">{item.name}</h3>
                          <span className="font-semibold text-slate-900 whitespace-nowrap">
                            {formatPrice(item.price, item.currency)}
                          </span>
                        </div>

                        {item.description && <p className="text-sm text-slate-600">{item.description}</p>}

                        <span
                          className={`inline-block rounded px-1.5 py-0.5 text-[10px] font-medium ${
                            item.allergenInfoVerified
                              ? 'bg-emerald-50 text-emerald-800 border border-emerald-200'
                              : 'bg-slate-100 text-slate-600 border border-slate-200'
                          }`}
                        >
                          {item.allergenInfoVerified
                            ? 'Allergen info verified'
                            : 'Allergen info unverified — ask server'}
                        </span>

                        {item.ingredients.length > 0 && (
                          <p className="text-xs text-slate-500">
                            <span className="font-medium text-slate-700">Ingredients: </span>
                            {item.ingredients
                              .map((ing) => (ing.isOptional ? `${ing.name} (optional)` : ing.name))
                              .join(', ')}
                          </p>
                        )}

                        {item.allergens.length > 0 && (
                          <div className="flex flex-wrap gap-1.5 pt-0.5">
                            {item.allergens.map((a) => (
                              <span
                                key={a.allergen}
                                title={a.notes ?? undefined}
                                className={`inline-flex items-center rounded-full px-2 py-0.5 text-[11px] font-medium ${
                                  a.severity === 'Contains'
                                    ? 'bg-rose-100 text-rose-800 border border-rose-200'
                                    : 'bg-amber-50 text-amber-800 border border-amber-200'
                                }`}
                              >
                                {a.severity === 'Contains' ? 'Contains' : 'May contain'}{' '}
                                {ALLERGEN_LABELS[a.allergen]}
                              </span>
                            ))}
                          </div>
                        )}
                      </div>
                      <div className="self-end">
                        <AddDish dish={item} />
                      </div>
                    </article>
                  ))}
                </div>
              </section>
            ))}
          </div>
        )}
        {!claimedReward && scanInfo && (
          <aside className="mb-24 mt-6 border-t border-slate-200 pt-5">
            <h2 className="font-semibold text-slate-900">Rewards for your next visit</h2>
            <p className="mt-1 text-sm text-slate-600">
              Already ordered with a waiter? Join and show your visit code before paying to earn points. You
              can also order without registering.
            </p>
            <Link
              className="mt-3 inline-block rounded-lg bg-slate-900 px-4 py-3 text-sm font-semibold text-white"
              to={`/scan/${encodeURIComponent(qrToken)}/join`}
            >
              Join for rewards
            </Link>
          </aside>
        )}
      </div>
      <CartLink />
    </div>
  );
}
