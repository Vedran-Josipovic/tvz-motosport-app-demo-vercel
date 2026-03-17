'use client';

import { useEffect, useState } from 'react';
import { useParams, useRouter } from 'next/navigation';
import { events, registrations, results, EventDetail, ResultsResponse, statusLabel, formatTime, ApiError } from '@/lib/api';
import { useAuth } from '@/lib/auth-context';

export default function EventDetailPage() {
  const params = useParams();
  const id = params.id as string;
  const { user } = useAuth();
  const router = useRouter();

  const [ev, setEv] = useState<EventDetail | null>(null);
  const [evResults, setEvResults] = useState<ResultsResponse | null>(null);
  const [loading, setLoading] = useState(true);
  const [registering, setRegistering] = useState(false);
  const [showRegForm, setShowRegForm] = useState(false);
  const [regError, setRegError] = useState('');
  const [regSuccess, setRegSuccess] = useState('');

  const [selectedClass, setSelectedClass] = useState('');
  const [vehicleMake, setVehicleMake] = useState('');
  const [vehicleModel, setVehicleModel] = useState('');
  const [vehicleYear, setVehicleYear] = useState(new Date().getFullYear());
  const [engineCc, setEngineCc] = useState(0);
  const [driveConfig, setDriveConfig] = useState('FWD');

  useEffect(() => {
    events.get(id).then(setEv).catch(() => router.push('/not-found'));
    results.get(id).then(setEvResults).catch(() => {});
    setLoading(false);
  }, [id]);

  const isRegistrationOpen = ev?.status === 'registrationopen' || ev?.status === 'registration_open';

  const handleRegister = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!user) { router.push(`/auth/login?returnUrl=/events/${id}`); return; }
    setRegistering(true);
    setRegError('');
    try {
      await registrations.submit(id, {
        eventClassId: selectedClass,
        vehicleMake,
        vehicleModel,
        vehicleYear,
        engineCc,
        driveConfig,
      });
      setRegSuccess('Registration submitted! You will receive a confirmation email.');
      setShowRegForm(false);
    } catch (err) {
      if (err instanceof ApiError) {
        if (err.code === 'DUPLICATE_REGISTRATION') setRegError('You already have an active registration for this event.');
        else if (err.code === 'EVENT_FULL') setRegError('This event has reached maximum capacity.');
        else setRegError(err.message);
      }
    }
    setRegistering(false);
  };

  if (loading || !ev) return <div className="text-center py-12 text-gray-500">Loading...</div>;

  const statusColors: Record<string, string> = {
    published: 'bg-green-100 text-green-700',
    registrationopen: 'bg-green-100 text-green-700',
    registration_open: 'bg-green-100 text-green-700',
    registrationclosed: 'bg-gray-100 text-gray-600',
    registration_closed: 'bg-gray-100 text-gray-600',
    resultspublished: 'bg-purple-100 text-purple-700',
    results_published: 'bg-purple-100 text-purple-700',
    cancelled: 'bg-red-100 text-red-700',
  };

  return (
    <div className="max-w-4xl mx-auto">
      {ev.status === 'cancelled' && (
        <div className="bg-red-50 border border-red-200 text-red-700 px-4 py-3 rounded-lg mb-6">
          <strong>Event Cancelled</strong>{ev.cancelledReason ? `: ${ev.cancelledReason}` : ''}
        </div>
      )}

      <div className="bg-white rounded-xl border border-gray-200 p-8 mb-6">
        <div className="flex items-start justify-between mb-4">
          <div>
            <span className="text-xs font-semibold uppercase tracking-wide text-blue-600 bg-blue-50 px-2 py-0.5 rounded">
              {ev.eventType}
            </span>
            <h1 className="text-3xl font-bold text-gray-900 mt-2">{ev.name}</h1>
          </div>
          <span className={`text-sm font-medium px-3 py-1 rounded-full ${statusColors[ev.status.toLowerCase()] || 'bg-gray-100 text-gray-600'}`}>
            {statusLabel(ev.status)}
          </span>
        </div>

        <div className="grid grid-cols-2 gap-6 mb-6">
          <div>
            <p className="text-sm text-gray-500 mb-1">Date</p>
            <p className="font-medium">{new Date(ev.startsAt).toLocaleDateString('en-GB', { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' })}</p>
            {ev.endsAt && <p className="text-sm text-gray-500">to {new Date(ev.endsAt).toLocaleDateString('en-GB')}</p>}
          </div>
          <div>
            <p className="text-sm text-gray-500 mb-1">Venue</p>
            <p className="font-medium">{ev.venueName}</p>
            <p className="text-sm text-gray-500">{ev.venueAddress}</p>
          </div>
          <div>
            <p className="text-sm text-gray-500 mb-1">Capacity</p>
            <p className="font-medium">{ev.confirmedCount} / {ev.maxCapacity} confirmed</p>
            {ev.waitlistEnabled && <p className="text-xs text-gray-500">Waitlist available</p>}
          </div>
          {ev.registrationOpensAt && (
            <div>
              <p className="text-sm text-gray-500 mb-1">Registration</p>
              <p className="text-sm">Opens: {new Date(ev.registrationOpensAt).toLocaleString('en-GB')}</p>
              {ev.registrationClosesAt && <p className="text-sm">Closes: {new Date(ev.registrationClosesAt).toLocaleString('en-GB')}</p>}
            </div>
          )}
        </div>

        {ev.description && (
          <div className="mb-6">
            <h2 className="text-lg font-semibold text-gray-900 mb-2">About</h2>
            <p className="text-gray-600 whitespace-pre-line">{ev.description}</p>
          </div>
        )}

        {ev.classes.length > 0 && (
          <div className="mb-6">
            <h2 className="text-lg font-semibold text-gray-900 mb-2">Competition Classes</h2>
            <div className="flex flex-wrap gap-2">
              {ev.classes.map(c => (
                <span key={c.id} className="bg-gray-100 text-gray-700 px-3 py-1 rounded-full text-sm">{c.name}</span>
              ))}
            </div>
          </div>
        )}

        {/* Registration */}
        {isRegistrationOpen && (
          <div className="border-t border-gray-100 pt-6">
            {regSuccess ? (
              <div className="bg-green-50 border border-green-200 text-green-700 px-4 py-3 rounded-lg text-sm">
                {regSuccess}
              </div>
            ) : !showRegForm ? (
              <button
                onClick={() => {
                  if (!user) { router.push(`/auth/login`); return; }
                  setShowRegForm(true);
                }}
                className="bg-blue-600 text-white px-6 py-3 rounded-lg font-medium hover:bg-blue-700"
              >
                Register for this event
              </button>
            ) : (
              <form onSubmit={handleRegister} className="space-y-4">
                <h3 className="text-lg font-semibold text-gray-900">Registration Form</h3>
                {regError && (
                  <div className="bg-red-50 border border-red-200 text-red-700 px-4 py-3 rounded-lg text-sm">{regError}</div>
                )}
                <div className="grid grid-cols-2 gap-4">
                  <div>
                    <label className="block text-sm font-medium text-gray-700 mb-1">Competition Class *</label>
                    <select
                      value={selectedClass}
                      onChange={e => setSelectedClass(e.target.value)}
                      required
                      className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm"
                    >
                      <option value="">Select class...</option>
                      {ev.classes.map(c => (
                        <option key={c.id} value={String(c.id)}>{c.name}</option>
                      ))}
                    </select>
                  </div>
                  <div>
                    <label className="block text-sm font-medium text-gray-700 mb-1">Drive Config *</label>
                    <select
                      value={driveConfig}
                      onChange={e => setDriveConfig(e.target.value)}
                      className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm"
                    >
                      {['FWD', 'RWD', 'AWD', '4WD'].map(d => <option key={d} value={d}>{d}</option>)}
                    </select>
                  </div>
                  <div>
                    <label className="block text-sm font-medium text-gray-700 mb-1">Vehicle Make *</label>
                    <input
                      type="text"
                      value={vehicleMake}
                      onChange={e => setVehicleMake(e.target.value)}
                      required
                      placeholder="e.g. Subaru"
                      className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm"
                    />
                  </div>
                  <div>
                    <label className="block text-sm font-medium text-gray-700 mb-1">Vehicle Model *</label>
                    <input
                      type="text"
                      value={vehicleModel}
                      onChange={e => setVehicleModel(e.target.value)}
                      required
                      placeholder="e.g. Impreza"
                      className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm"
                    />
                  </div>
                  <div>
                    <label className="block text-sm font-medium text-gray-700 mb-1">Year *</label>
                    <input
                      type="number"
                      value={vehicleYear}
                      onChange={e => setVehicleYear(Number(e.target.value))}
                      required
                      min={1960}
                      max={new Date().getFullYear() + 1}
                      className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm"
                    />
                  </div>
                  <div>
                    <label className="block text-sm font-medium text-gray-700 mb-1">Engine (cc) *</label>
                    <input
                      type="number"
                      value={engineCc || ''}
                      onChange={e => setEngineCc(Number(e.target.value))}
                      required
                      min={1}
                      placeholder="e.g. 2000"
                      className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm"
                    />
                  </div>
                </div>
                <div className="flex gap-3">
                  <button
                    type="submit"
                    disabled={registering}
                    className="bg-blue-600 text-white px-6 py-2 rounded-lg font-medium hover:bg-blue-700 disabled:opacity-50"
                  >
                    {registering ? 'Submitting...' : 'Submit Registration'}
                  </button>
                  <button
                    type="button"
                    onClick={() => setShowRegForm(false)}
                    className="border border-gray-300 text-gray-600 px-6 py-2 rounded-lg hover:bg-gray-50"
                  >
                    Cancel
                  </button>
                </div>
              </form>
            )}
          </div>
        )}
      </div>

      {/* Entry List */}
      {ev.entryList && ev.entryList.length > 0 && (
        <div className="bg-white rounded-xl border border-gray-200 p-8 mb-6">
          <h2 className="text-xl font-semibold text-gray-900 mb-4">Entry List ({ev.entryList.length})</h2>
          <div className="overflow-x-auto">
            <table className="w-full text-sm">
              <thead>
                <tr className="text-left text-gray-500 border-b">
                  <th className="pb-2 pr-4">#</th>
                  <th className="pb-2 pr-4">Driver</th>
                  <th className="pb-2 pr-4">Class</th>
                  <th className="pb-2">Vehicle</th>
                </tr>
              </thead>
              <tbody>
                {ev.entryList.map(entry => (
                  <tr key={entry.id} className="border-b border-gray-50">
                    <td className="py-2 pr-4 font-mono font-medium">{entry.startNumber ?? '-'}</td>
                    <td className="py-2 pr-4">{entry.displayName}</td>
                    <td className="py-2 pr-4">{entry.className}</td>
                    <td className="py-2">{entry.vehicleYear} {entry.vehicleMake} {entry.vehicleModel}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {/* Results */}
      {evResults && (
        <div className="bg-white rounded-xl border border-gray-200 p-8" id="results">
          <h2 className="text-xl font-semibold text-gray-900 mb-4">Results</h2>
          {evResults.classes.map(cls => (
            <div key={cls.className} className="mb-6">
              <h3 className="font-semibold text-gray-700 mb-2">{cls.className}</h3>
              <table className="w-full text-sm">
                <thead>
                  <tr className="text-left text-gray-500 border-b">
                    <th className="pb-2 pr-3">Rank</th>
                    <th className="pb-2 pr-3">#</th>
                    <th className="pb-2 pr-3">Driver</th>
                    <th className="pb-2 pr-3">Vehicle</th>
                    <th className="pb-2">Result</th>
                  </tr>
                </thead>
                <tbody>
                  {cls.results.map((row, i) => (
                    <tr key={i} className={`border-b border-gray-50 ${row.flag !== 'finisher' ? 'text-gray-400' : ''}`}>
                      <td className="py-2 pr-3 font-bold">{row.flag === 'finisher' ? row.rank : ''}</td>
                      <td className="py-2 pr-3 font-mono">{row.startNumber}</td>
                      <td className="py-2 pr-3">{row.displayName}</td>
                      <td className="py-2 pr-3 text-gray-500">{row.vehicleSummary}</td>
                      <td className="py-2">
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
    </div>
  );
}
