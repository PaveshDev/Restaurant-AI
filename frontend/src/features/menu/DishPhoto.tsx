import { useState } from 'react';

type Props = { src?: string | null; name?: string; size?: number; className?: string; contain?: boolean };
export function DishPhoto({ src, name = '', size = 256, className = 'size-16 rounded-lg', contain = false }: Props) {
  const [failed, setFailed] = useState<string>();
  if (!src || failed === src) return null;
  const optimized = src.replace(
    /^(https:\/\/res\.cloudinary\.com\/[\w-]+\/image\/upload\/)(?=v\d+\/restaurantai\/)/,
    '$1' + (contain ? 'c_limit' : 'c_fill') + ',w_' + size + ',h_' + size + ',f_auto,q_auto/',
  );
  const url = failed === optimized ? src : optimized;
  return (
    <img
      loading="lazy"
      decoding="async"
      src={url}
      width={size}
      height={size}
      alt={name}
      referrerPolicy="no-referrer"
      className={'shrink-0 object-cover bg-slate-100 ' + className}
      onError={() => setFailed(url)}
    />
  );
}
