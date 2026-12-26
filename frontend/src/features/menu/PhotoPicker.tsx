import { useState } from 'react';
import { useMutation } from '@tanstack/react-query';
import { apiClient } from '@/api/client';
import { problem } from '../loyalty/requests';
import { DishPhoto } from './DishPhoto';
import photos from '@/menu-images.json';

export function PhotoPicker({
  value,
  change,
  logo = false,
  busy,
}: {
  value: string;
  change: (url: string) => void;
  logo?: boolean;
  busy: (pending: boolean) => void;
}) {
  const [error, setError] = useState('');
  const upload = useMutation({
    mutationFn: async (file: File) => {
      const data = new FormData();
      data.append('file', file);
      return (
        await apiClient.post<{ imageUrl: string }>('/menu/photos', data, {
          headers: { 'Content-Type': 'multipart/form-data' },
          timeout: 90000,
        })
      ).data;
    },
    onMutate: () => busy(true),
    onSettled: () => busy(false),
    onSuccess: (data) => change(data.imageUrl),
  });
  return (
    <fieldset className="space-y-2 text-sm" disabled={upload.isPending}>
      <legend className="font-medium">{logo ? 'Restaurant logo' : 'Dish photo'}</legend>
      {!logo && (
        <div className="flex flex-wrap gap-2">
          {Object.entries(photos).map(([slug, url]) => (
            <button
              key={slug}
              type="button"
              aria-label={'Select ' + slug.replaceAll('-', ' ')}
              title={slug.replaceAll('-', ' ')}
              className="rounded-lg border-2 border-transparent p-0.5 aria-pressed:border-teal-700 focus-visible:outline-2"
              aria-pressed={value === url}
              onClick={() => change(url)}
            >
              <DishPhoto src={url} size={128} className="size-12 rounded-md" />
            </button>
          ))}
        </div>
      )}
      <label className="block">
        Upload a public image to Cloudinary (up to 8 MB)
        <input
          className="mt-1 block w-full text-xs file:mr-2 file:rounded-md file:bg-slate-100 file:px-3 file:py-2"
          type="file"
          accept="image/jpeg,image/png,image/webp"
          onChange={(e) => {
            const file = e.target.files?.[0];
            e.target.value = '';
            if (!file) return;
            upload.reset();
            setError('');
            if (
              file.size > 8 * 1024 * 1024 ||
              !['image/jpeg', 'image/png', 'image/webp'].includes(file.type)
            )
              setError('Choose a JPEG, PNG or WebP up to 8 MB.');
            else upload.mutate(file);
          }}
        />
      </label>
      {upload.isPending && <p role="status">Uploading photo…</p>}
      {(error || upload.isError) && (
        <p className="text-red-800" role="alert">
          {error || problem(upload.error)}
        </p>
      )}
      {value && (
        <div className="flex items-center gap-3">
          <DishPhoto src={value} name="Selected photo" />
          <button type="button" onClick={() => change('')} className="underline">
            Clear selection
          </button>
        </div>
      )}
    </fieldset>
  );
}
