'use client';

import { useEffect, useState, useCallback } from 'react';
import { useParams, useRouter } from 'next/navigation';
import Link from 'next/link';
import {
  events, registrations, results,
  EventDetail, RegistrationListResponse, ResultsResponse, ResultRow,
  statusLabel, formatTime, ApiError,
} from '@/lib/api';
import { useAuth } from '@/lib/auth-context';

type Tab = 'overview' | 'registrations' | 'results';
const STATUS_TRANSITIONS: Record<string, string[]> = {
  draft: ['published'],
  published: ['registrationopen', 'cancelled'],
  registrationopen: ['registrationclosed', 'cancelled'],
  registrationclosed: ['resultspublished', 'cancelled'],
};

export default function ManageEventPage() {
  const params = useParams();
  const id = params.id as string;
  const { user, loading } = useAuth();
  const router = useRouter();

  const [ev, setEv] = useState<EventDetail | null>(null);
  const [tab, setTab] = useState<Tab>('overview');
  const [fetching, setFetching] = useState(true);

  // Registrations state
  const [regData, setRegData] = useState<RegistrationListResponse | null>(null);
  const [regStatus, setRegStatus] = useState('');
  const [updatingReg, setUpdatingReg] = useState<string | null>(null);
  const [startNumberEdits, setStartNumberEdits] = useState<Record<string, string>>({});

  // Results state
  const [evResults, setEvResults] = useState<ResultsResponse | null>(null);
  const [resultType, setResultType] = useState<'time' | 'score'>('time');
  const [resultRows, setResultRows] = useState<Record<string, { flag: string; timeMs: string; score: string }>>({});
  const [savingResults, setSavingResults] = useState(false);
  const [resultsMsg, setResultsMsg] = useState('');
  const [publishingResults, setPublishingResults] = useState(false);

  // Status transition
  const [changingStatus, setChangingStatus] = useState(false);
  const [cancelReason, setCancelReason] = useState('');
  const [showCancelForm, setShowCancelForm] = useState(false);
  const [statusError, setStatusError] = useState('');

  const loadEvent = useCallback(() => {
    events.getOrganiser(id).then(setEv).catch(() => router.push('/dashboard'));
  }, [id]);

  const loadRegistrations = useCallback(() => {
    const qs = regStatus ? { status: regStatus } : undefined;
    registrations.list(id, qs).then(setRegData).catch(() => {});
  }, [id, regStatus]);

  const loadResults = useCallback(() => {
    results.getDraft(id).then(r => {
      setEvResults(r);
      // Pre-populate result rows from existing data
      r.classes.forEach(cls => {
        cls.results.forEach(() => {
          // registrationId not available in draft results; rows populated on load from confirmed regs
        });
      });
    }).catch(() => {});
  }, [id]);

  useEffect(() => {
    if (!loading && !user) { router.push('/auth/login'); return; }
    if (user) {
      loadEvent();
      setFetching(false);
    }
  }, [user, loading]);

  useEffect(() => {
    if (tab === 'registrations') loadRegistrations();
    if (tab === 'results') {
      loadRegistrations(); // need reg list for result entry
      loadResults();
    }
  }, [tab, regStatus]);

  // Build resultRows from confirmed registrations for result entry
  useEffect(() => {
    if (!regData) return;
    setResultRows(prev => {
      const next = { ...prev };
      regData.items.filter(r => r.status === 'confirmed').forEach(r => {
        if (!next[r.id]) next[r.id] = { flag: 'finisher', timeMs: '', score: '' };
      });
      return next;
    });
  }, [regData]);

  const handleStatusChange = async (newStatus: string) => {
    setChangingStatus(true);
    setStatusError('');
    try {
      await events.update(id, { status: newStatus });
      loadEvent();
    } catch (err) {
      if (err instanceof ApiError) setStatusError(err.message);
    }
    setChangingStatus(false);
  };

  const handleCancel = async (e: React.FormEvent) => {
    e.preventDefault();
    setChangingStatus(true);
    setStatusError('');
    try {
      await events.cancel(id, cancelReason || undefined);
      loadEvent();
      setShowCancelForm(false);
    } catch (err) {
      if (err instanceof ApiError) setStatusError(err.message);
    }
    setChangingStatus(false);
  };

  const handleUpdateReg = async (regId: string, data: { status?: string; startNumber?: number }) => {
    setUpdatingReg(regId);
    try {
      await registrations.update(regId, data);
      loadRegistrations();
    } catch (err) {
      if (err instanceof ApiError) alert(err.message);
    }
    setUpdatingReg(null);
  };

  const handleWithdraw = async (regId: string) => {
    if (!confirm('Withdraw this registration?')) return;
    setUpdatingReg(regId);
    try {
      await registrations.withdraw(regId);
      loadRegistrations();
    } catch (err) {
      if (err instanceof ApiError) alert(err.message);
    }
    setUpdatingReg(null);
  };

  const handleSaveResults = async () => {
    setSavingResults(true);
    setResultsMsg('');
    const rows: ResultRow[] = Object.entries(resultRows).map(([regId, v]) => ({
      registrationId: regId,
      flag: v.flag,
      ...(resultType === 'time' && v.timeMs ? { timeMs: Math.round(parseFloat(v.timeMs) * 1000) } : {}),
      ...(resultType === 'score' && v.score ? { score: parseFloat(v.score) } : {}),
    }));
    try {
      await results.save(id, { resultType, rows });
      setResultsMsg('Results saved successfully.');
      loadResults();
    } catch (err) {
      if (err instanceof ApiError) setResultsMsg(`Error: ${err.message}`);
    }
    setSavingResults(false);
  };

  const handlePublishResults = async () => {
    if (!confirm('Publish results? This will notify all participants.')) return;
    setPublishingResults(true);
    try {
      await results.publish(id);
      setResultsMsg('Results published!');
      loadEvent();
      loadResults();
    } catch (err) {
      if (err instanceof ApiError) setResultsMsg(`Error: ${err.message}`);
    }
    setPublishingResults(false);
  };

  if (loading || fetching || !ev) return <div className="text-center py-12 text-gray-500">Loading...</div>;

  const nextStatuses = STATUS_TRANSITIONS[ev.status.toLowerCase()] || [];
  const confirmedRegs = regData?.items.filter(r => r.status === 'confirmed') || [];
  const statusColors: Record<string, string> = {
    pending: 'bg-yellow-100 text-yellow-700',
    confirmed: 'bg-green-100 text-green-700',
    waitlisted: 'bg-blue-100 text-blue-700',
    rejected: 'bg-red-100 text-red-700',
    withdrawn: 'bg-gray-100 text-gray-500',
  };

  return (
    <div className="max-w-6xl mx-auto">
      {/* Header */}
      <div className="flex items-start justify-between mb-6">
        <div>
          <div className="flex items-center gap-3 mb-2">
            <Link href="/dashboard" className="text-gray-400 hover:text-gray-600 text-sm">← Dashboard</Link>
          </div>
          <h1 className="text-2xl font-bold text-gray-900">{ev.name}</h1>
          <p className="text-gray-500 text-sm mt-1">
            {ev.eventType} · {new Date(ev.startsAt).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric' })}
          </p>
        </div>
        <span className={`text-sm font-medium px-3 py-1 rounded-full ${
          ev.status === 'cancelled' ? 'bg-red-100 text-red-700' :
          ev.status === 'draft' ? 'bg-yellow-100 text-yellow-700' :
          ev.status.includes('result') ? 'bg-purple-100 text-purple-700' :
          ev.status.includes('registration') ? 'bg-green-100 text-green-700' :
          'bg-green-100 text-green-700'
        }`}>
          {statusLabel(ev.status)}
        </span>
      </div>

      {/* Status Actions */}
      {ev.status !== 'cancelled' && ev.status !== 'resultspublished' && ev.status !== 'results_published' && (
        <div className="bg-white rounded-xl border border-gray-200 p-4 mb-6">
          <div className="flex items-center gap-3 flex-wrap">
            <span className="text-sm font-medium text-gray-700">Status actions:</span>
            {nextStatuses.filter(s => s !== 'cancelled').map(s => (
              <button
                key={s}
                onClick={() => handleStatusChange(s)}
                disabled={changingStatus}
                className="text-sm bg-blue-600 text-white px-4 py-1.5 rounded-lg hover:bg-blue-700 disabled:opacity-50"
              >
                {changingStatus ? '...' : `→ ${statusLabel(s)}`}
              </button>
            ))}
            {nextStatuses.includes('cancelled') && !showCancelForm && (
              <button
                onClick={() => setShowCancelForm(true)}
                className="text-sm border border-red-300 text-red-600 px-4 py-1.5 rounded-lg hover:bg-red-50"
              >
                Cancel Event
              </button>
            )}
            {showCancelForm && (
              <form onSubmit={handleCancel} className="flex items-center gap-2 flex-1">
                <input
                  type="text"
                  value={cancelReason}
                  onChange={e => setCancelReason(e.target.value)}
                  placeholder="Reason for cancellation (optional)"
                  className="flex-1 border border-gray-300 rounded-lg px-3 py-1.5 text-sm"
                />
                <button type="submit" disabled={changingStatus} className="text-sm bg-red-600 text-white px-4 py-1.5 rounded-lg hover:bg-red-700 disabled:opacity-50">
                  Confirm Cancel
                </button>
                <button type="button" onClick={() => setShowCancelForm(false)} className="text-sm text-gray-500 px-2">
                  ✕
                </button>
              </form>
            )}
          </div>
          {statusError && <p className="text-red-600 text-sm mt-2">{statusError}</p>}
        </div>
      )}

      {/* Tabs */}
      <div className="flex border-b border-gray-200 mb-6">
        {(['overview', 'registrations', 'results'] as Tab[]).map(t => (
          <button
            key={t}
            onClick={() => setTab(t)}
            className={`px-5 py-3 text-sm font-medium border-b-2 -mb-px capitalize ${
              tab === t ? 'border-blue-600 text-blue-600' : 'border-transparent text-gray-500 hover:text-gray-700'
            }`}
          >
            {t}
            {t === 'registrations' && regData && (
              <span className="ml-1.5 bg-gray-100 text-gray-600 text-xs px-1.5 py-0.5 rounded-full">
                {regData.counts.confirmed}✓
              </span>
            )}
          </button>
        ))}
      </div>

      {/* Overview Tab */}
      {tab === 'overview' && (
        <div className="grid grid-cols-2 gap-6">
          <div className="bg-white rounded-xl border border-gray-200 p-6">
            <h2 className="text-lg font-semibold text-gray-900 mb-4">Event Details</h2>
            <dl className="space-y-3 text-sm">
              <div><dt className="text-gray-500">Venue</dt><dd className="font-medium">{ev.venueName}</dd></div>
              <div><dt className="text-gray-500">Address</dt><dd>{ev.venueAddress}</dd></div>
              <div><dt className="text-gray-500">Starts</dt><dd>{new Date(ev.startsAt).toLocaleString('en-GB')}</dd></div>
              {ev.endsAt && <div><dt className="text-gray-500">Ends</dt><dd>{new Date(ev.endsAt).toLocaleString('en-GB')}</dd></div>}
              {ev.registrationOpensAt && <div><dt className="text-gray-500">Reg. Opens</dt><dd>{new Date(ev.registrationOpensAt).toLocaleString('en-GB')}</dd></div>}
              {ev.registrationClosesAt && <div><dt className="text-gray-500">Reg. Closes</dt><dd>{new Date(ev.registrationClosesAt).toLocaleString('en-GB')}</dd></div>}
            </dl>
          </div>
          <div className="bg-white rounded-xl border border-gray-200 p-6">
            <h2 className="text-lg font-semibold text-gray-900 mb-4">Capacity</h2>
            <div className="text-4xl font-bold text-gray-900 mb-1">{ev.confirmedCount} <span className="text-xl text-gray-400 font-normal">/ {ev.maxCapacity}</span></div>
            <p className="text-sm text-gray-500 mb-4">confirmed entries</p>
            <div className="w-full bg-gray-100 rounded-full h-2 mb-2">
              <div className="bg-blue-600 h-2 rounded-full" style={{ width: `${Math.min(100, (ev.confirmedCount / ev.maxCapacity) * 100)}%` }} />
            </div>
            {ev.waitlistEnabled && <p className="text-xs text-gray-500">Waitlist enabled</p>}
          </div>
          {ev.classes.length > 0 && (
            <div className="bg-white rounded-xl border border-gray-200 p-6 col-span-2">
              <h2 className="text-lg font-semibold text-gray-900 mb-3">Competition Classes</h2>
              <div className="flex flex-wrap gap-2">
                {ev.classes.map(c => (
                  <span key={c.id} className="bg-gray-100 text-gray-700 px-3 py-1 rounded-full text-sm">{c.name}</span>
                ))}
              </div>
            </div>
          )}
          {ev.description && (
            <div className="bg-white rounded-xl border border-gray-200 p-6 col-span-2">
              <h2 className="text-lg font-semibold text-gray-900 mb-3">Description</h2>
              <p className="text-gray-600 text-sm whitespace-pre-line">{ev.description}</p>
            </div>
          )}
          <div className="col-span-2 flex gap-3">
            <a
              href={registrations.exportCsv(id)}
              target="_blank"
              rel="noopener noreferrer"
              className="border border-gray-300 text-gray-600 px-4 py-2 rounded-lg text-sm hover:bg-gray-50"
            >
              Export CSV
            </a>
            <button
              onClick={async () => {
                await events.update(id, { entryListVisible: !ev.entryListVisible });
                loadEvent();
              }}
              className="border border-gray-300 text-gray-600 px-4 py-2 rounded-lg text-sm hover:bg-gray-50"
            >
              {ev.entryListVisible ? 'Hide Entry List' : 'Show Entry List'}
            </button>
          </div>
        </div>
      )}

      {/* Registrations Tab */}
      {tab === 'registrations' && (
        <div>
          <div className="flex items-center gap-4 mb-4">
            <div className="flex gap-2 text-sm flex-wrap">
              {regData && Object.entries(regData.counts).map(([s, count]) => (
                <button
                  key={s}
                  onClick={() => setRegStatus(regStatus === s ? '' : s)}
                  className={`px-3 py-1 rounded-full border ${regStatus === s ? 'bg-blue-600 text-white border-blue-600' : 'border-gray-300 text-gray-600 hover:bg-gray-50'}`}
                >
                  {statusLabel(s)} ({count})
                </button>
              ))}
            </div>
          </div>

          {!regData || regData.items.length === 0 ? (
            <div className="bg-white rounded-xl border border-gray-200 p-8 text-center text-gray-500">
              No registrations {regStatus ? `with status "${statusLabel(regStatus)}"` : 'yet'}.
            </div>
          ) : (
            <div className="bg-white rounded-xl border border-gray-200 overflow-hidden">
              <table className="w-full text-sm">
                <thead className="bg-gray-50 border-b border-gray-200">
                  <tr>
                    <th className="text-left px-4 py-3 font-medium text-gray-700">#</th>
                    <th className="text-left px-4 py-3 font-medium text-gray-700">Participant</th>
                    <th className="text-left px-4 py-3 font-medium text-gray-700">Class</th>
                    <th className="text-left px-4 py-3 font-medium text-gray-700">Vehicle</th>
                    <th className="text-left px-4 py-3 font-medium text-gray-700">Status</th>
                    <th className="text-left px-4 py-3 font-medium text-gray-700">Start #</th>
                    <th className="px-4 py-3"></th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-gray-100">
                  {regData.items.map(reg => (
                    <tr key={reg.id} className="hover:bg-gray-50">
                      <td className="px-4 py-3 font-mono text-xs text-gray-400">{reg.id.slice(0, 8)}</td>
                      <td className="px-4 py-3 font-medium">{reg.participant?.displayName ?? '—'}</td>
                      <td className="px-4 py-3 text-gray-500">{reg.eventClass?.name ?? '—'}</td>
                      <td className="px-4 py-3 text-gray-500">{reg.vehicleYear} {reg.vehicleMake} {reg.vehicleModel}</td>
                      <td className="px-4 py-3">
                        <span className={`text-xs font-medium px-2 py-0.5 rounded-full ${statusColors[reg.status] || 'bg-gray-100 text-gray-600'}`}>
                          {statusLabel(reg.status)}
                        </span>
                      </td>
                      <td className="px-4 py-3">
                        {reg.status === 'confirmed' ? (
                          <div className="flex items-center gap-1">
                            <input
                              type="number"
                              value={startNumberEdits[reg.id] ?? reg.startNumber ?? ''}
                              onChange={e => setStartNumberEdits(prev => ({ ...prev, [reg.id]: e.target.value }))}
                              onBlur={() => {
                                const val = startNumberEdits[reg.id];
                                if (val !== undefined && val !== String(reg.startNumber)) {
                                  handleUpdateReg(reg.id, { startNumber: parseInt(val) || undefined });
                                }
                              }}
                              className="w-16 border border-gray-300 rounded px-2 py-0.5 text-sm"
                              min={1}
                            />
                          </div>
                        ) : (
                          <span className="text-gray-400">—</span>
                        )}
                      </td>
                      <td className="px-4 py-3">
                        <div className="flex items-center gap-2 justify-end">
                          {reg.status === 'pending' && (
                            <>
                              <button
                                onClick={() => handleUpdateReg(reg.id, { status: 'confirmed' })}
                                disabled={updatingReg === reg.id}
                                className="text-xs text-green-600 hover:text-green-800 font-medium"
                              >
                                Confirm
                              </button>
                              <button
                                onClick={() => handleUpdateReg(reg.id, { status: 'rejected' })}
                                disabled={updatingReg === reg.id}
                                className="text-xs text-red-500 hover:text-red-700"
                              >
                                Reject
                              </button>
                            </>
                          )}
                          {(reg.status === 'confirmed' || reg.status === 'pending') && (
                            <button
                              onClick={() => handleWithdraw(reg.id)}
                              disabled={updatingReg === reg.id}
                              className="text-xs text-gray-400 hover:text-gray-600"
                            >
                              Withdraw
                            </button>
                          )}
                          {updatingReg === reg.id && <span className="text-xs text-gray-400">...</span>}
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </div>
      )}

      {/* Results Tab */}
      {tab === 'results' && (
        <div className="space-y-6">
          {confirmedRegs.length === 0 ? (
            <div className="bg-white rounded-xl border border-gray-200 p-8 text-center text-gray-500">
              No confirmed entries to enter results for.
            </div>
          ) : (
            <>
              <div className="bg-white rounded-xl border border-gray-200 p-6">
                <div className="flex items-center justify-between mb-4">
                  <h2 className="text-lg font-semibold text-gray-900">Enter Results</h2>
                  <div className="flex gap-2">
                    <button
                      onClick={() => setResultType('time')}
                      className={`text-sm px-4 py-1.5 rounded-lg border ${resultType === 'time' ? 'bg-blue-600 text-white border-blue-600' : 'border-gray-300 text-gray-600'}`}
                    >
                      Time
                    </button>
                    <button
                      onClick={() => setResultType('score')}
                      className={`text-sm px-4 py-1.5 rounded-lg border ${resultType === 'score' ? 'bg-blue-600 text-white border-blue-600' : 'border-gray-300 text-gray-600'}`}
                    >
                      Score
                    </button>
                  </div>
                </div>

                <table className="w-full text-sm">
                  <thead className="border-b border-gray-100">
                    <tr className="text-left text-gray-500">
                      <th className="pb-2 pr-3">#</th>
                      <th className="pb-2 pr-3">Driver</th>
                      <th className="pb-2 pr-3">Class</th>
                      <th className="pb-2 pr-3">Vehicle</th>
                      <th className="pb-2 pr-3">Flag</th>
                      <th className="pb-2">{resultType === 'time' ? 'Time (s.mmm)' : 'Score'}</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-gray-50">
                    {confirmedRegs.map(reg => {
                      const row = resultRows[reg.id] || { flag: 'finisher', timeMs: '', score: '' };
                      const isFinisher = row.flag === 'finisher';
                      return (
                        <tr key={reg.id}>
                          <td className="py-2 pr-3 font-mono">{reg.startNumber ?? '—'}</td>
                          <td className="py-2 pr-3 font-medium">{reg.participant?.displayName}</td>
                          <td className="py-2 pr-3 text-gray-500">{reg.eventClass?.name}</td>
                          <td className="py-2 pr-3 text-gray-500">{reg.vehicleMake} {reg.vehicleModel}</td>
                          <td className="py-2 pr-3">
                            <select
                              value={row.flag}
                              onChange={e => setResultRows(prev => ({ ...prev, [reg.id]: { ...prev[reg.id] || { flag: 'finisher', timeMs: '', score: '' }, flag: e.target.value } }))}
                              className="border border-gray-300 rounded px-2 py-1 text-sm"
                            >
                              <option value="finisher">Finisher</option>
                              <option value="dns">DNS</option>
                              <option value="dnf">DNF</option>
                              <option value="dsq">DSQ</option>
                            </select>
                          </td>
                          <td className="py-2">
                            {isFinisher && (
                              <input
                                type="number"
                                step="0.001"
                                value={resultType === 'time' ? row.timeMs : row.score}
                                onChange={e => setResultRows(prev => ({
                                  ...prev,
                                  [reg.id]: {
                                    ...prev[reg.id] || { flag: 'finisher', timeMs: '', score: '' },
                                    ...(resultType === 'time' ? { timeMs: e.target.value } : { score: e.target.value })
                                  }
                                }))}
                                placeholder={resultType === 'time' ? 'e.g. 65.234' : 'e.g. 42.5'}
                                className="w-28 border border-gray-300 rounded px-2 py-1 text-sm"
                              />
                            )}
                          </td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>

                {resultsMsg && (
                  <div className={`mt-4 text-sm px-4 py-2 rounded-lg ${resultsMsg.startsWith('Error') ? 'bg-red-50 text-red-700' : 'bg-green-50 text-green-700'}`}>
                    {resultsMsg}
                  </div>
                )}

                <div className="flex gap-3 mt-4">
                  <button
                    onClick={handleSaveResults}
                    disabled={savingResults}
                    className="bg-blue-600 text-white px-5 py-2 rounded-lg text-sm font-medium hover:bg-blue-700 disabled:opacity-50"
                  >
                    {savingResults ? 'Saving...' : 'Save Results'}
                  </button>
                  {evResults && !evResults.publishedAt && (
                    <button
                      onClick={handlePublishResults}
                      disabled={publishingResults}
                      className="bg-purple-600 text-white px-5 py-2 rounded-lg text-sm font-medium hover:bg-purple-700 disabled:opacity-50"
                    >
                      {publishingResults ? 'Publishing...' : 'Publish Results'}
                    </button>
                  )}
                  {evResults?.publishedAt && (
                    <span className="text-sm text-purple-600 self-center">
                      Published {new Date(evResults.publishedAt).toLocaleString('en-GB')}
                    </span>
                  )}
                </div>
              </div>

              {/* Draft rankings preview */}
              {evResults && evResults.classes.length > 0 && (
                <div className="bg-white rounded-xl border border-gray-200 p-6">
                  <h2 className="text-lg font-semibold text-gray-900 mb-4">Current Rankings Preview</h2>
                  {evResults.classes.map(cls => (
                    <div key={cls.className} className="mb-4">
                      <h3 className="font-medium text-gray-700 mb-2">{cls.className}</h3>
                      <table className="w-full text-sm">
                        <thead>
                          <tr className="text-left text-gray-500 border-b">
                            <th className="pb-2 pr-3">Rank</th>
                            <th className="pb-2 pr-3">#</th>
                            <th className="pb-2 pr-3">Driver</th>
                            <th className="pb-2">Result</th>
                          </tr>
                        </thead>
                        <tbody>
                          {cls.results.map((row, i) => (
                            <tr key={i} className={`border-b border-gray-50 ${row.flag !== 'finisher' ? 'text-gray-400' : ''}`}>
                              <td className="py-1.5 pr-3 font-bold">{row.flag === 'finisher' ? row.rank : ''}</td>
                              <td className="py-1.5 pr-3 font-mono">{row.startNumber}</td>
                              <td className="py-1.5 pr-3">{row.displayName}</td>
                              <td className="py-1.5">
                                {row.flag === 'finisher'
                                  ? (row.timeMs ? formatTime(row.timeMs) : row.score)
                                  : row.flag.toUpperCase()}
                              </td>
                            </tr>
                          ))}
                        </tbody>
                      </table>
                    </div>
                  ))}
                </div>
              )}
            </>
          )}
        </div>
      )}
    </div>
  );
}
