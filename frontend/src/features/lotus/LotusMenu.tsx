import { motion, AnimatePresence, useReducedMotion, MotionConfig, type Variants } from 'framer-motion';
import { useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import type { PublicMenuDto, PublicScanInfoDto, AllergenType, PublicMenuItemDto as Dish } from '@/types';
import { useTableCart } from '../orders/useTableCart';
import { money } from '../orders/orderClient';
import { DishPhoto } from '../menu/DishPhoto';
import { ScanPage } from '../scan/ScanPage';
import photos from './photos.json';
import kitchenChecks from './kitchenChecks.json';
import originals from '@/menu-images.json';
import './lotus.css';

type Props = {
  info: PublicScanInfoDto;
  menu: PublicMenuDto;
  categories: PublicMenuDto['categories'];
  search: string;
  onSearch: (s: string) => void;
  labels: Record<AllergenType, string>;
  excluded: AllergenType[];
  toggle: (a: AllergenType) => void;
  selected: string;
  onSelect: (s: string) => void;
  reset: () => void;
  fallback: boolean;
  claimed: boolean;
};
const icons = {
  bag: 'M4 7h16l1 14H3L4 7ZM8 9V6a4 4 0 1 1 8 0v3',
  spark: 'M10 3Q9 12 2 13q7 1 8 9 1-8 8-9-7-1-8-10ZM19 2v6m-3-3h6',
  plus: 'M4 12h16M12 4v16',
  minus: 'M4 12h16',
  search: 'M17 10a7 7 0 1 1-14 0 7 7 0 1 1 14 0Zm-2 5 6 6',
  filter:
    'M3 7h5m4 0h9M3 17h10m4 0h4M12 7a2 2 0 1 1-4 0 2 2 0 1 1 4 0Zm5 10a2 2 0 1 1-4 0 2 2 0 1 1 4 0Z',
};
function Icon({ name }: { name: keyof typeof icons }) {
  return (
    <svg
      width="20"
      height="20"
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.65"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden
    >
      <path d={icons[name]} />
    </svg>
  );
}
function Lotus() {
  return (
    <svg
      className="lg-flower"
      viewBox="0 0 62 52"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.65"
      aria-hidden
    >
      <path d="M31 41Q13 23 31 2Q49 23 31 41ZM31 41Q10 39 10 12Q28 17 31 41ZM31 41Q52 39 52 12Q34 17 31 41ZM31 41Q9 48 2 24Q15 24 31 41ZM31 41Q53 48 60 24Q47 24 31 41ZM14 46Q31 53 48 46" />
    </svg>
  );
}
function Add({ dish, hero = false }: { dish: Dish; hero?: boolean }) {
  const { cart, count, change } = useTableCart();
  const line = cart.lines.find((i) => i.id === dish.id);
  const qty = line?.quantity ?? 0;
  return (
    <div className={'lg-add' + (hero ? ' lg-order' : '')}>
      {line && (
        <>
          <button
            aria-label={'Remove one ' + dish.name}
            onClick={() => change(dish, qty - 1, line.notes)}
          >
            <Icon name="minus" />
          </button>
          <strong aria-live="polite">{qty}</strong>
        </>
      )}
      <button
        aria-label={'Add ' + dish.name}
        disabled={count >= 30 || qty >= 10}
        onClick={() => change(dish, qty + 1, line?.notes)}
      >
        {!line && hero && 'Add to order'}
        <Icon name="plus" />
      </button>
    </div>
  );
}
// Adapted from mcdonalds animation/Hero.jsx and Navbar.jsx.
const MotionLink = motion.create(Link);
const slideVariants = {
  initial: (dir: number) => ({ x: dir === 1 ? '100%' : '-100%' }),
  animate: { x: '0%' },
  exit: (dir: number) => ({ x: dir === 1 ? '-100%' : '100%' }),
};

const navContainerVariants: Variants = {
  hidden: { opacity: 0, y: -20 },
  visible: {
    opacity: 1,
    y: 0,
    transition: {
      duration: 0.6,
      ease: [0.16, 1, 0.3, 1],
      staggerChildren: 0.1,
    },
  },
};

const itemVariants: Variants = {
  hidden: { opacity: 0, y: -10 },
  visible: { opacity: 1, y: 0, transition: { duration: 0.4 } },
};

type PhotoKey = keyof typeof photos;
// Only the original full-frame photos need their matching transparent versions.
const cutouts = new Map<string, string>(
  (['vegetable-kottu', 'coconut-roti', 'fresh-lime-juice'] as const).map((key) => [originals[key], photos[key]]),
);
function menuPhoto(dish: Dish) {
  return dish.imageUrl && (cutouts.get(dish.imageUrl) ?? dish.imageUrl);
}
const specials: { name: string; image: PhotoKey; accents: PhotoKey[]; colour: string }[] = [
  { name: 'Chicken Kottu', image: 'chicken-kottu', accents: ['masalaChicken', 'carrot', 'onion', 'chilli', 'curryLeaves', 'lemon'], colour: '#823b21' },
  { name: 'Vegetable Kottu', image: 'vegetable-kottu', accents: ['carrot', 'curryLeaves', 'onion', 'chilli', 'carrot', 'curryLeaves'], colour: '#104937' },
  { name: 'Double Burger', image: 'burger', accents: ['tomato', 'leaf', 'cucum'], colour: '#884123' },
  { name: 'Coconut Roti', image: 'coconut-roti', accents: ['leaf', 'tomato', 'mint'], colour: '#883f22' },
  { name: 'Golden Fries', image: 'golden-fries', accents: ['fry', 'fry', 'fry'], colour: '#8a3619' },
  { name: 'Fresh Lime Juice', image: 'fresh-lime-juice', accents: ['ice', 'mint', 'lemon'], colour: '#176052' },
  { name: 'Chicken Bites', image: 'chicken', accents: ['p1', 'chilli', 'p2', 'curryLeaves', 'p3', 'lemon'], colour: '#97461c' },
  { name: 'Cookie Swirl', image: 'cookie-swirl', accents: ['flu1', 'flu2', 'flu3'], colour: '#43312a' },
  { name: 'Burger Combo', image: 'combo', accents: ['fry', 'tomato', 'ice'], colour: '#793427' },
  { name: 'Iced Cola', image: 'coco-cola', accents: ['ice', 'lemon', 'ice'], colour: '#4e3025' },
  { name: 'Bites Duo', image: 'bites-duo', accents: ['p3', 'lemon', 'p2', 'chilli', 'p1', 'curryLeaves'], colour: '#86441d' },
  { name: 'Soda Trio', image: 'drinks-combo', accents: ['ice', 'lemon', 'mint'], colour: '#155760' },
  { name: 'Feast Box', image: 'feast-box', accents: ['fry', 'ice', 'tomato'], colour: '#663225' },
];
const photo = (src: string, w: number) =>
  src.replace('/upload/', '/upload/c_limit,w_' + w + ',f_auto,q_auto/');

// Each portion has its own orderable ID and price, even when it shares a photo.
const portionSuffix = / - (Single|Regular|Half sawan|Full sawan|1 pc|4 pcs)$/;
const questions: Record<string, { typical: string; check: string }> = kitchenChecks;

function DishDetails({ items, labels }: { items: Dish[]; labels: Props['labels'] }) {
  const [first] = items;
  const details = (item: Dish) => JSON.stringify([item.ingredients, item.allergens, item.allergenInfoVerified]);
  const shared = items.every((item) => details(item) === details(first));
  return (
    <details>
      <summary>Ingredients &amp; allergens</summary>
      {(shared ? [first] : items).map((item) => {
        const question = questions[item.name.replace(portionSuffix, '')];
        return (
          <div key={item.id} className="lg-food-info">
            {!shared && <strong>{item.name.match(portionSuffix)?.[1] ?? item.name}</strong>}
            <strong>Main ingredients</strong>
            <p>{item.ingredients.map((i) => i.name + (i.isOptional ? ' (optional)' : '')).join(', ') || 'Ask your server for the ingredient list.'}</p>
            {!item.allergenInfoVerified && question && (
              <>
                <strong>Typical preparation</strong>
                <p>{question.typical}</p>
              </>
            )}
            {item.allergens.length > 0 && <strong>Listed allergens</strong>}
            {item.allergens.map((a) => (
              <p key={a.allergen}>
                {a.severity === 'Contains' ? 'Contains' : 'May contain'} {labels[a.allergen]}
                {a.notes && ' · ' + a.notes}
              </p>
            ))}
            {!item.allergenInfoVerified && question && (
              <>
                <strong>Allergy considerations</strong>
                <p>{question.check}</p>
              </>
            )}
            {!item.allergens.length && (!question || item.allergenInfoVerified) && <p>Allergen details available from the team.</p>}
          </div>
        );
      })}
    </details>
  );
}
function groupPortions<T extends Dish>(items: T[]) {
  const groups = new Map<string, T[]>();
  for (const item of items) {
    const title = item.name.replace(portionSuffix, '');
    const key = title === item.name ? item.id : title + '|' + item.imageUrl;
    const group = groups.get(key);
    if (group) group.push(item);
    else groups.set(key, [item]);
  }
  return [...groups.values()];
}

const themes: Record<string, { colour: string; accents: PhotoKey[] }> = {
  Biryani: { colour: '#174b39', accents: ['mint', 'lemon', 'tomato'] },
  'Sawan Biriyani': { colour: '#743625', accents: ['lemon', 'mint', 'cucum'] },
  'Burgers & bites': { colour: '#89411e', accents: ['tomato', 'leaf', 'cucum'] },
  Rice: { colour: '#18574c', accents: ['carrot', 'chilli', 'onion'] },
  'Curries & Breads': { colour: '#773229', accents: ['mint', 'tomato', 'leaf'] },
  'Chicken Sides': { colour: '#80411f', accents: ['masalaChicken', 'chilli', 'curryLeaves', 'onion', 'lemon', 'chilli'] },
};

// Six positions around the plate. The upper left and right are most visible on phones.
function floatingIngredients(dish: Dish, category: string): PhotoKey[] {
  const name = dish.name.replace(portionSuffix, '').toLowerCase();
  if (category === 'Biryani' || category === 'Sawan Biriyani') {
    if (name.includes('fish')) return ['fishFry', 'lemon', 'curryLeaves', 'chilli', 'onion', 'mint'];
    if (name.includes('mutton')) return ['mutton', 'chilli', 'mint', 'onion', 'curryLeaves', 'lemon'];
    if (name.includes('beef')) return ['beefCube', 'mint', 'onion', 'chilli', 'beefCube', 'curryLeaves'];
    if (name.includes('egg')) return ['eggHalf', 'mint', 'onion', 'chilli', 'eggHalf', 'curryLeaves'];
    if (name.includes('rambo')) return ['chilli', 'p1', 'curryLeaves', 'onion', 'p2', 'mint'];
    if (name.includes('chicken')) return ['masalaChicken', 'mint', 'onion', 'chilli', 'eggHalf', 'curryLeaves'];
  }
  if (name.includes('nasi goreng')) return ['friedEgg', 'chilli', 'cucum', 'carrot', 'onion', 'chilli'];
  if (name.includes('chicken fried rice')) return ['carrot', 'masalaChicken', 'onion', 'chilli', 'carrot', 'curryLeaves'];
  if (name.includes('chicken maharani')) return ['masalaChicken', 'curryLeaves', 'tomato', 'chilli', 'onion', 'mint'];
  if (name.includes('chicken lollipop')) return ['masalaChicken', 'chilli', 'onion', 'curryLeaves', 'chilli', 'lemon'];
  return themes[category].accents;
}

function Feature({ dishes }: { dishes: (Dish & { categoryName: string })[] }) {
  const [current, setCurrent] = useState(0);
  const reduced = useReducedMotion();
  const region = useRef<HTMLElement>(null);
  const [direction, setDirection] = useState(1);
  const touch = useRef([0, 0]);
  const [paused, setPaused] = useState(false);
  const classics = specials.flatMap((special) => {
    const dish = dishes.find((d) => d.name.trim().toLowerCase() === special.name.toLowerCase());
    return dish ? [{ dish, ...special, src: menuPhoto(dish) || photos[special.image] }] : [];
  });
  const classicIds = new Set(classics.map(({ dish }) => dish.id));
  // Alternate categories so the first few slides show a range of dishes.
  const collections = Object.entries(themes).map(([category, theme]) =>
    groupPortions(dishes.filter((d) => d.categoryName === category)).flatMap(([dish]) =>
      dish.imageUrl && !classicIds.has(dish.id)
        ? [{ dish, colour: theme.colour, accents: floatingIngredients(dish, category), src: dish.imageUrl }]
        : [],
    ),
  );
  const featured = Array.from({ length: Math.max(...collections.map((c) => c.length)) }, (_, i) =>
    collections.flatMap((c) => c[i] ? [c[i]] : []),
  ).flat();
  const slides = featured.flatMap((slide, i) => {
    const classic = classics[Math.floor(i / 2)];
    return i % 2 && classic ? [slide, classic] : [slide];
  }).concat(classics.slice(Math.floor(featured.length / 2)));
  const index = current % (slides.length || 1);
  const count = slides.length;
  const nextSlide = count > 1 ? slides[(index + 1) % count] : undefined;
  const nextPhoto = nextSlide && photo(nextSlide.src, 960);
  const nextAccents = nextSlide?.accents.map((key) => photo(photos[key], 400)).join(' ');

  useEffect(() => {
    if (!nextPhoto || !nextAccents || paused) return;
    const next = new Image();
    next.src = nextPhoto;
    for (const url of new Set(nextAccents.split(' '))) {
      const image = new Image();
      image.src = url;
    }
    const timer = window.setInterval(() => {
      if (!next.complete || document.hidden || region.current?.querySelector('.lg-add button:is(:active, :focus-visible)')) return;
      setDirection(1);
      setCurrent((value) => (value + 1) % count);
    }, 4000);
    return () => window.clearInterval(timer);
  }, [count, paused, nextPhoto, nextAccents]);

  if (!slides.length) return null;
  const { dish, src, accents, colour } = slides[index];
  const key = dish.id;
  const title = dish.name.replace(portionSuffix, '');
  const portion = dish.name.match(portionSuffix)?.[1];
  const parts = title.replace(/\s*\(.*\)$/, '').trim().split(' ');
  function move(step: number) {
    setDirection(step);
    setCurrent((index + step + slides.length) % slides.length);
  }
  return (
    <section
      ref={region}
      aria-label="Featured dishes"
      aria-roledescription="carousel"
      className="lg-feature"
      data-paused={paused}
      onKeyDown={(e) => {
        if (e.key === 'ArrowLeft' || e.key === 'ArrowRight') {
          e.preventDefault();
          move(e.key === 'ArrowLeft' ? -1 : 1);
        }
      }}
      onTouchStart={(e) => {
        const t = e.touches[0];
        touch.current = [t.clientX, t.clientY];
      }}
      onTouchEnd={(e) => {
        const t = e.changedTouches[0],
          x = touch.current[0] - t.clientX;
        if (Math.abs(x) > 55 && Math.abs(x) > Math.abs(touch.current[1] - t.clientY)) move(Math.sign(x));
      }}
    >
      <div className="lg-stage">
        <div className="bg-slides-container" aria-hidden>
          {[0, 1, 2].map((slideIndex) => (
            <div key={slideIndex} className="bg-slide-track">
              <AnimatePresence initial={false} custom={direction}>
                <motion.div
                  key={key + '-' + slideIndex}
                  custom={direction}
                  variants={slideVariants}
                  initial="initial"
                  animate="animate"
                  exit="exit"
                  transition={{
                    duration: reduced ? 0 : 0.95,
                    ease: [0.16, 1, 0.3, 1],
                    delay: reduced ? 0 : slideIndex * 0.06,
                  }}
                  className="bg-slide-panel"
                  style={{
                    backgroundImage: `radial-gradient(circle at 72% 48%, ${colour} 5%, color-mix(in srgb, ${colour}, black 45%))`,
                    backgroundSize: '100% 300%',
                    backgroundPosition: 'center ' + slideIndex * 50 + '%',
                  }}
                >
                  {slideIndex === 1 && <div className="slide-bg-word">{parts.at(-1)}</div>}
                </motion.div>
              </AnimatePresence>
            </div>
          ))}
        </div>

        <div className="lg-copy" aria-live="off">
          <AnimatePresence mode="popLayout" custom={direction}>
            <motion.div
              key={key}
              custom={direction}
              variants={{
                initial: (dir: number) => ({ x: dir * 150, opacity: 0, filter: 'blur(10px)' }),
                exit: (dir: number) => ({
                  x: -dir * 150,
                  opacity: 0,
                  filter: 'blur(10px)',
                  pointerEvents: 'none',
                  transition: { duration: 0.3 },
                }),
              }}
              initial={reduced ? false : 'initial'}
              animate={{ x: 0, opacity: 1, filter: 'blur(0px)' }}
              exit={reduced ? undefined : 'exit'}
              transition={{ duration: 0.6, delay: reduced ? 0 : 0.18, ease: [0.16, 1, 0.3, 1] }}
            >
              <h1 className={title.length > 17 ? 'lg-long-title' : undefined}>{title}</h1>
              <span className="lg-label">{dish.categoryName}{portion && ' · ' + portion}</span>
              <motion.p
                initial={reduced ? false : { x: direction * -30, opacity: 0, filter: 'blur(5px)' }}
                animate={{ x: 0, opacity: 1, filter: 'blur(0px)' }}
                transition={{ duration: 0.6, delay: 0.05, ease: [0.16, 1, 0.3, 1] }}
              >
                {dish.description}
              </motion.p>
              <div className="lg-price">
                <Add dish={dish} hero />
                <b>{money(dish.price, dish.currency)}</b>
              </div>
            </motion.div>
          </AnimatePresence>
        </div>
        <div className="lg-art">
          <button
            type="button"
            className="lg-motion-toggle"
            aria-label={paused ? 'Resume featured dishes' : 'Pause featured dishes'}
            onClick={() => setPaused((value) => !value)}
          >
            <span>{paused ? 'Resume' : 'Pause'}</span>
          </button>
          <AnimatePresence custom={direction}>
            <motion.div
              key={key}
              className="lg-plate"
              custom={direction}
              variants={{
                exit: (dir: number) => ({
                  scale: 0.2,
                  rotate: -90 * dir,
                  opacity: 0,
                  y: 0,
                  transition: { duration: 0.42, ease: [0.4, 0, 1, 1] },
                }),
              }}
              initial={reduced ? false : { scale: 0.2, rotate: direction * 90, opacity: 0 }}
              animate={{ scale: 1, rotate: 0, opacity: 1 }}
              exit={reduced ? undefined : 'exit'}
              transition={{
                type: 'spring',
                delay: reduced ? 0 : 0.18,
                stiffness: 65,
                damping: 15,
              }}
            >
              <img
                className="lg-dish"
                src={photo(src, 960)}
                fetchPriority="high"
                alt=""
                onError={(e) => {
                  if (dish.imageUrl && e.currentTarget.src !== dish.imageUrl)
                    e.currentTarget.src = dish.imageUrl;
                }}
              />
            </motion.div>
          </AnimatePresence>
          {/* Persistent wrappers keep the drift moving across dish changes. */}
          {(accents.length === 3 ? [...accents, ...accents] : accents).map((src, i) => (
            <div key={i} className={'lg-ingredient ingredient-' + i}>
              <AnimatePresence custom={direction}>
                <motion.img
                  key={key}
                  custom={direction}
                  src={photo(photos[src], 400)}
                  data-ingredient={src}
                  onError={({ currentTarget }) => {
                    const fallback = photo(photos[src], 256);
                    if (currentTarget.src === fallback) currentTarget.hidden = true;
                    else currentTarget.src = fallback;
                  }}
                  alt=""
                  initial={
                    reduced
                      ? { opacity: 0 }
                      : {
                          opacity: 0,
                          x: direction * 300,
                          y: i < 3 ? -150 : 150,
                          rotate: i < 3 ? -60 : 60,
                        }
                  }
                  animate={{ opacity: 0.58, x: 0, y: 0, rotate: 0 }}
                  variants={{
                    exit: (dir: number) =>
                      reduced
                        ? { opacity: 0 }
                        : { opacity: 0, x: -dir * 300, y: i < 3 ? -150 : 150, rotate: i < 3 ? 60 : -60 },
                  }}
                  exit="exit"
                  transition={{ duration: reduced ? 0.25 : 0.95, ease: [0.16, 1, 0.3, 1] }}
                />
              </AnimatePresence>
            </div>
          ))}
        </div>
      </div>
    </section>
  );
}
export function LotusMenu({
  info,
  menu,
  categories,
  search,
  onSearch,
  labels,
  excluded,
  toggle,
  selected,
  onSelect,
  reset,
  fallback,
  claimed,
}: Props) {
  const { qrToken, count, total, cart } = useTableCart();
  useEffect(() => {
    if (window.location.hash === '#menu') document.getElementById('menu')?.scrollIntoView();
  }, []);
  const path = '/scan/' + encodeURIComponent(qrToken);
  const [filters, setFilters] = useState(false);
  return (
    <main className="lotus">
      <title>{info.restaurantName} · Table menu</title>
      <div className="lg-scroll">
        <div className="lg-green" id="top">
          <MotionConfig reducedMotion="user">
            <motion.header
              className="lg-wrap"
              initial="hidden"
              animate="visible"
              variants={navContainerVariants}
            >
              <motion.a
                href="#top"
                className="lg-logo"
                whileHover={{ scale: 1.1, rotate: [0, -5, 5, 0] }}
                transition={{ duration: 0.3 }}
              >
                <Lotus />
                <span>
                  Lotus Grove<small>Colombo</small>
                </span>
              </motion.a>
              <nav>
                <motion.a href="#menu" variants={itemVariants} whileHover={{ y: -3 }}>
                  Menu
                </motion.a>
                <motion.a href="#rewards" variants={itemVariants} whileHover={{ y: -3 }}>
                  {claimed ? 'My codes' : 'Rewards'}
                </motion.a>
                {info.aiAssistantEnabled !== false && (
                  <MotionLink variants={itemVariants} whileHover={{ y: -3 }} to={path + '/chat'}>
                    <Icon name="spark" />
                    Ask AI
                  </MotionLink>
                )}
              </nav>
              <MotionLink
                variants={itemVariants}
                whileHover={{ scale: 1.05 }}
                whileTap={{ scale: 0.95 }}
                className="lg-bag"
                aria-label={'View cart, ' + count + ' items'}
                to={path + '/cart'}
              >
                <Icon name="bag" />
                <b>{count}</b>
              </MotionLink>
            </motion.header>
            <div className="lg-wrap">
              <Feature
                dishes={menu.categories
                  .flatMap((c) => c.items.map((item) => ({ ...item, categoryName: c.name })))
                  .filter((d) => !d.allergens.some((a) => excluded.includes(a.allergen)))}
              />
            </div>
          </MotionConfig>
        </div>
        <section className="lg-wrap lg-menu" id="menu">
          {fallback && <p role="status">Menu chat is unavailable. Please ask your server for help.</p>}
          <div className="lg-tools">
            <h2>Our menu</h2>
            <label>
              <Icon name="search" />
              <input
                type="search"
                placeholder="Search the menu"
                aria-label="Search dishes or ingredients"
                value={search}
                onChange={(e) => onSearch(e.target.value)}
              />
            </label>
            <button aria-expanded={filters} onClick={() => setFilters(!filters)}>
              <Icon name="filter" />
              Allergens{excluded.length ? ' (' + excluded.length + ')' : ''}
            </button>
          </div>
          <p className="lg-notice">
            <strong>Food allergies</strong> · Typical preparations are examples and may differ from our recipes.
            Please tell your server about any allergies before ordering so they can check ingredients and cross-contact.
            {(filters || excluded.length > 0) && ' Filters hide only listed allergens. Other dishes may still contain them.'}
          </p>
          {filters && (
            <div className="lg-filters">
              {(Object.keys(labels) as AllergenType[]).map((a) => (
                <button key={a} aria-pressed={excluded.includes(a)} onClick={() => toggle(a)}>
                  {labels[a]}
                </button>
              ))}
            </div>
          )}
          {menu.categories.length > 1 && (
            <div className="lg-filters">
              {[{ id: 'all', name: 'All dishes' }, ...menu.categories].map((c) => (
                <button key={c.id} aria-pressed={selected === c.id} onClick={() => onSelect(c.id)}>
                  {c.name}
                </button>
              ))}
            </div>
          )}
          {!categories.length && (
            <p role="status">
              {menu.categories.length
                ? 'No matching dishes. '
                : 'The menu is currently empty. Please ask your server.'}
              {menu.categories.length > 0 && (
                <button className="underline" onClick={reset}>
                  Reset filters
                </button>
              )}
            </p>
          )}
          {categories.map((c) => (
            <section key={c.id}>
              {menu.categories.length > 1 && <h3>{c.name}</h3>}
              <div className="lg-grid">
                {groupPortions(c.items).map(([item, ...others]) => (
                  <article key={item.id}>
                    <div className="lg-photo-frame">
                      <DishPhoto src={menuPhoto(item)} size={768} name={item.name} className="lg-photo" contain />
                    </div>
                    <div className="lg-card">
                      <h3>{item.name.replace(portionSuffix, '')}</h3>
                      <p>{item.description}</p>
                      <DishDetails items={[item, ...others]} labels={labels} />
                      <footer>
                        {[item, ...others].map((option) => (
                          <div key={option.id}>
                            <span>
                              {option.name.match(portionSuffix)?.[1]}
                              <b>{money(option.price, option.currency)}</b>
                            </span>
                            <Add dish={option} />
                          </div>
                        ))}
                      </footer>
                    </div>
                  </article>
                ))}
              </div>
            </section>
          ))}
        </section>
        <section className="lg-rewards" id="rewards">
          <div className="lg-wrap">
            <div>
              <Lotus />
              <span className="lg-label">Lotus Grove rewards</span>
              <h2>{claimed ? 'Your visit & rewards' : 'Join the Grove'}</h2>
              {!claimed && <h3>{info.welcomeDealTitle}</h3>}
              <p>
                Already ordered with your waiter? Show your visit code before paying to earn points on this
                meal.
              </p>
              <p>
                {!claimed && 'Registration is optional. '}
                <a href="#menu">Back to the menu ↑</a>
              </p>
            </div>
            <ScanPage embedded />
          </div>
        </section>
      </div>
      {count > 0 && (
        <Link className="lg-checkout" to={path + '/cart'}>
          <Icon name="bag" />
          View cart ({count}) <b>{money(total, cart.lines[0].currency)}</b>
        </Link>
      )}
    </main>
  );
}
