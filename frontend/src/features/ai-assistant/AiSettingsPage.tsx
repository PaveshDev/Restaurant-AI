import { useEffect, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { aiApi } from '@/api/aiApi';
import { StaffLayout } from '@/components/layout/StaffLayout';

export function AiSettingsPage() {
  const queryClient = useQueryClient();

  const { data: settings, isLoading: settingsLoading } = useQuery({
    queryKey: ['ai-settings'],
    queryFn: aiApi.getSettings,
  });

  const { data: usage } = useQuery({
    queryKey: ['ai-usage'],
    queryFn: aiApi.getUsage,
  });

  const { data: notes = [], isLoading: notesLoading } = useQuery({
    queryKey: ['ai-knowledge'],
    queryFn: aiApi.listKnowledge,
  });

  const [enabled, setEnabled] = useState(true);
  const [greeting, setGreeting] = useState('');
  const [dailyLimit, setDailyLimit] = useState(200);

  const [noteTitle, setNoteTitle] = useState('');
  const [noteContent, setNoteContent] = useState('');

  useEffect(() => {
    if (settings) {
      setEnabled(settings.aiAssistantEnabled);
      setGreeting(settings.aiGreeting ?? '');
      setDailyLimit(settings.dailyAiMessageLimit);
    }
  }, [settings]);

  const saveSettingsMutation = useMutation({
    mutationFn: aiApi.updateSettings,
    onSuccess: (updated) => {
      queryClient.setQueryData(['ai-settings'], updated);
      queryClient.invalidateQueries({ queryKey: ['ai-usage'] });
    },
  });

  const createNoteMutation = useMutation({
    mutationFn: aiApi.createKnowledge,
    onSuccess: () => {
      setNoteTitle('');
      setNoteContent('');
      queryClient.invalidateQueries({ queryKey: ['ai-knowledge'] });
    },
  });

  const toggleNoteMutation = useMutation({
    mutationFn: ({ id, title, content, isActive }: { id: string; title: string; content: string; isActive: boolean }) =>
      aiApi.updateKnowledge(id, { title, content, isActive }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['ai-knowledge'] }),
  });

  const deleteNoteMutation = useMutation({
    mutationFn: aiApi.deleteKnowledge,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['ai-knowledge'] }),
  });

  return (
    <StaffLayout>
      <div className="space-y-6">
        <section className="rounded-xl bg-white border border-slate-200 p-6 space-y-4">
          <div>
            <h2 className="text-base font-semibold text-slate-900">AI Menu Assistant Settings</h2>
            <p className="text-sm text-slate-600">
              Control whether QR diners land on the AI chat menu, customize the greeting, and manage daily usage budgets.
            </p>
          </div>

          {settingsLoading ? (
            <p className="text-sm text-slate-500">Loading AI settings...</p>
          ) : (
            <form
              onSubmit={(e) => {
                e.preventDefault();
                saveSettingsMutation.mutate({
                  aiAssistantEnabled: enabled,
                  aiGreeting: greeting.trim() || null,
                  dailyAiMessageLimit: dailyLimit,
                });
              }}
              className="space-y-4 max-w-2xl"
            >
              <label className="flex items-center gap-2.5 text-sm font-medium text-slate-800 cursor-pointer">
                <input
                  type="checkbox"
                  checked={enabled}
                  onChange={(e) => setEnabled(e.target.checked)}
                  className="h-4 w-4 rounded border-slate-300"
                />
                Enable AI Chat Menu for diners (disabling falls back to the classic menu)
              </label>

              <div>
                <label className="block text-sm font-medium text-slate-700">Welcome Greeting</label>
                <input
                  type="text"
                  maxLength={300}
                  value={greeting}
                  onChange={(e) => setGreeting(e.target.value)}
                  placeholder="Welcome! Ask me about dishes, ingredients, or dietary options."
                  className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>

              <div>
                <label className="block text-sm font-medium text-slate-700">Daily AI Message Limit</label>
                <input
                  type="number"
                  min={1}
                  value={dailyLimit}
                  onChange={(e) => setDailyLimit(Number(e.target.value))}
                  className="mt-1 w-40 rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>

              <div className="flex items-center gap-3">
                <button
                  type="submit"
                  disabled={saveSettingsMutation.isPending}
                  className="rounded-lg bg-slate-900 px-4 py-2 text-sm font-medium text-white hover:bg-slate-800"
                >
                  {saveSettingsMutation.isPending ? 'Saving...' : 'Save AI Settings'}
                </button>
                {saveSettingsMutation.isSuccess && (
                  <span className="text-sm text-emerald-700">Saved.</span>
                )}
              </div>
            </form>
          )}
        </section>

        {usage && (
          <section className="rounded-xl bg-white border border-slate-200 p-6 space-y-3">
            <h2 className="text-base font-semibold text-slate-900">AI Usage Summary</h2>
            <div className="grid grid-cols-2 sm:grid-cols-4 gap-3 text-sm">
              <div className="rounded-lg bg-slate-50 border border-slate-200 p-3">
                <p className="text-xs text-slate-500">Today (UTC)</p>
                <p className="text-lg font-semibold text-slate-900">
                  {usage.requestsTodayUtc} / {usage.dailyLimit}
                </p>
              </div>
              <div className="rounded-lg bg-slate-50 border border-slate-200 p-3">
                <p className="text-xs text-slate-500">Total Requests</p>
                <p className="text-lg font-semibold text-slate-900">
                  {usage.successfulRequests} ok · {usage.failedRequests} err
                </p>
              </div>
              <div className="rounded-lg bg-slate-50 border border-slate-200 p-3">
                <p className="text-xs text-slate-500">Total Tokens</p>
                <p className="text-lg font-semibold text-slate-900">
                  {usage.totalInputTokens + usage.totalOutputTokens}
                </p>
              </div>
              <div className="rounded-lg bg-slate-50 border border-slate-200 p-3">
                <p className="text-xs text-slate-500">Avg Latency</p>
                <p className="text-lg font-semibold text-slate-900">{usage.averageLatencyMs} ms</p>
              </div>
            </div>
          </section>
        )}

        <section className="rounded-xl bg-white border border-slate-200 p-6 space-y-4">
          <div>
            <h2 className="text-base font-semibold text-slate-900">Kitchen &amp; Allergen Knowledge Notes</h2>
            <p className="text-sm text-slate-600">
              Add cross-contact warnings or kitchen preparation notes (e.g., shared fryers) that the AI assistant must surface when relevant.
            </p>
          </div>

          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (!noteTitle.trim() || !noteContent.trim()) return;
              createNoteMutation.mutate({
                title: noteTitle.trim(),
                content: noteContent.trim(),
                isActive: true,
              });
            }}
            className="space-y-3 max-w-2xl"
          >
            <input
              type="text"
              required
              maxLength={150}
              value={noteTitle}
              onChange={(e) => setNoteTitle(e.target.value)}
              placeholder="Title (e.g. Shared Fryer Cross-Contact)"
              className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
            />
            <textarea
              required
              rows={2}
              maxLength={1500}
              value={noteContent}
              onChange={(e) => setNoteContent(e.target.value)}
              placeholder="Details (e.g. Our fryer is shared with breaded items containing gluten.)"
              className="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
            />
            <button
              type="submit"
              disabled={createNoteMutation.isPending}
              className="rounded-lg bg-slate-900 px-4 py-2 text-sm font-medium text-white hover:bg-slate-800"
            >
              Add Knowledge Note
            </button>
          </form>

          {notesLoading ? (
            <p className="text-sm text-slate-500">Loading knowledge notes...</p>
          ) : notes.length === 0 ? (
            <p className="text-sm text-slate-500">No knowledge notes added yet.</p>
          ) : (
            <ul className="divide-y divide-slate-200">
              {notes.map((note) => (
                <li key={note.id} className="py-3 flex flex-col sm:flex-row sm:items-center justify-between gap-2">
                  <div>
                    <div className="flex items-center gap-2">
                      <span className="font-medium text-sm text-slate-900">{note.title}</span>
                      <span
                        className={`rounded-full px-2 py-0.5 text-[10px] font-medium ${
                          note.isActive ? 'bg-emerald-100 text-emerald-800' : 'bg-slate-100 text-slate-600'
                        }`}
                      >
                        {note.isActive ? 'Active' : 'Inactive'}
                      </span>
                    </div>
                    <p className="text-xs text-slate-600 mt-0.5">{note.content}</p>
                  </div>
                  <div className="flex gap-2 shrink-0">
                    <button
                      type="button"
                      onClick={() =>
                        toggleNoteMutation.mutate({
                          id: note.id,
                          title: note.title,
                          content: note.content,
                          isActive: !note.isActive,
                        })
                      }
                      className="rounded border border-slate-300 px-2.5 py-1 text-xs text-slate-700 hover:bg-slate-100"
                    >
                      {note.isActive ? 'Disable' : 'Enable'}
                    </button>
                    <button
                      type="button"
                      onClick={() => deleteNoteMutation.mutate(note.id)}
                      className="rounded border border-red-200 px-2.5 py-1 text-xs text-red-600 hover:bg-red-50"
                    >
                      Delete
                    </button>
                  </div>
                </li>
              ))}
            </ul>
          )}
        </section>
      </div>
    </StaffLayout>
  );
}
