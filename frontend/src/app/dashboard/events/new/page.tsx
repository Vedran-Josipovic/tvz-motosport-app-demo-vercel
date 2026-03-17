'use client';

import { useState } from 'react';
import { useRouter } from 'next/navigation';
import Link from 'next/link';
import { events, ApiError } from '@/lib/api';
import { useAuth } from '@/lib/auth-context';

const EVENT_TYPES = ['Rally', 'Autocross', 'Hillclimb', 'TrackDay', 'Other'];

export default function NewEventPage() {
  const { user, loading } = useAuth();
  const router = useRouter();
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState('');

  const [name, setName] = useState('');
  const [eventType, setEventType] = useState('Autocross');
  const [description, setDescription] = useState('');
  const [startsAt, setStartsAt] = useState('');
  const [endsAt, setEndsAt] = useState('');
  const [venueName, setVenueName] = useState('');
  const [venueAddress, setVenueAddress] = useState('');
  const [venueCity, setVenueCity] = useState('');
  const [timezone, setTimezone] = useState('Europe/Zagreb');
  const [maxCapacity, setMaxCapacity] = useState(50);
  const [waitlistEnabled, setWaitlistEnabled] = useState(false);
  const [registrationOpensAt, setRegistrationOpensAt] = useState('');
  const [registrationClosesAt, setRegistrationClosesAt] = useState('');
  const [classes, setClasses] = useState<string[]>(['']);

  if (!loading && !user) {
    router.push('/auth/login');
    return null;
  }

  const addClassRow = () => setClasses(prev => [...prev, '']);
  const removeClassRow = (i: number) => setClasses(prev => prev.filter((_, idx) => idx !== i));
  const updateClass = (i: number, val: string) => setClasses(prev => prev.map((c, idx) => idx === i ? val : c));

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError('');
    setSubmitting(true);
    try {
      const validClasses = classes.filter(c => c.trim());
      const ev = await events.create({
        name,
        eventType,
        description,
        startsAt: new Date(startsAt).toISOString(),
        endsAt: endsAt ? new Date(endsAt).toISOString() : undefined,
        venueName,
        venueAddress: venueAddress + (venueCity ? `, ${venueCity}` : ''),
        timezone,
        maxCapacity,
        waitlistEnabled,
        registrationOpensAt: registrationOpensAt ? new Date(registrationOpensAt).toISOString() : undefined,
        registrationClosesAt: registrationClosesAt ? new Date(registrationClosesAt).toISOString() : undefined,
        classes: validClasses.map(n => ({ name: n })),
      });
      router.push(`/dashboard/events/${ev.id}`);
    } catch (err) {
      if (err instanceof ApiError) setError(err.message);
      else setError('Failed to create event. Please try again.');
    }
    setSubmitting(false);
  };

  return (
    <div className="max-w-3xl mx-auto">
      <div className="flex items-center gap-3 mb-8">
        <Link href="/dashboard" className="text-gray-400 hover:text-gray-600 text-sm">← Dashboard</Link>
        <span className="text-gray-300">/</span>
        <h1 className="text-2xl font-bold text-gray-900">Create New Event</h1>
      </div>

      <form onSubmit={handleSubmit} className="space-y-6">
        {error && (
          <div className="bg-red-50 border border-red-200 text-red-700 px-4 py-3 rounded-lg text-sm">{error}</div>
        )}

        <div className="bg-white rounded-xl border border-gray-200 p-6 space-y-4">
          <h2 className="text-lg font-semibold text-gray-900">Basic Details</h2>
          <div>
            <label className="block text-sm font-medium text-gray-700 mb-1">Event Name *</label>
            <input
              type="text"
              value={name}
              onChange={e => setName(e.target.value)}
              required
              className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm"
              placeholder="e.g. Summer Autocross Championship 2026"
            />
          </div>
          <div className="grid grid-cols-2 gap-4">
            <div>
              <label className="block text-sm font-medium text-gray-700 mb-1">Event Type *</label>
              <select
                value={eventType}
                onChange={e => setEventType(e.target.value)}
                className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm"
              >
                {EVENT_TYPES.map(t => <option key={t} value={t}>{t}</option>)}
              </select>
            </div>
            <div>
              <label className="block text-sm font-medium text-gray-700 mb-1">Max Capacity *</label>
              <input
                type="number"
                value={maxCapacity}
                onChange={e => setMaxCapacity(Number(e.target.value))}
                required
                min={1}
                max={10000}
                className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm"
              />
            </div>
          </div>
          <div>
            <label className="block text-sm font-medium text-gray-700 mb-1">Description</label>
            <textarea
              value={description}
              onChange={e => setDescription(e.target.value)}
              rows={3}
              className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm"
              placeholder="Event description, rules, requirements..."
            />
          </div>
          <div className="flex items-center gap-2">
            <input
              type="checkbox"
              id="waitlist"
              checked={waitlistEnabled}
              onChange={e => setWaitlistEnabled(e.target.checked)}
              className="rounded border-gray-300"
            />
            <label htmlFor="waitlist" className="text-sm text-gray-700">Enable waitlist when capacity is full</label>
          </div>
        </div>

        <div className="bg-white rounded-xl border border-gray-200 p-6 space-y-4">
          <h2 className="text-lg font-semibold text-gray-900">Date &amp; Time</h2>
          <div className="grid grid-cols-2 gap-4">
            <div>
              <label className="block text-sm font-medium text-gray-700 mb-1">Start Date/Time *</label>
              <input
                type="datetime-local"
                value={startsAt}
                onChange={e => setStartsAt(e.target.value)}
                required
                className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm"
              />
            </div>
            <div>
              <label className="block text-sm font-medium text-gray-700 mb-1">End Date/Time</label>
              <input
                type="datetime-local"
                value={endsAt}
                onChange={e => setEndsAt(e.target.value)}
                className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm"
              />
            </div>
            <div>
              <label className="block text-sm font-medium text-gray-700 mb-1">Registration Opens</label>
              <input
                type="datetime-local"
                value={registrationOpensAt}
                onChange={e => setRegistrationOpensAt(e.target.value)}
                className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm"
              />
            </div>
            <div>
              <label className="block text-sm font-medium text-gray-700 mb-1">Registration Closes</label>
              <input
                type="datetime-local"
                value={registrationClosesAt}
                onChange={e => setRegistrationClosesAt(e.target.value)}
                className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm"
              />
            </div>
          </div>
        </div>

        <div className="bg-white rounded-xl border border-gray-200 p-6 space-y-4">
          <h2 className="text-lg font-semibold text-gray-900">Venue</h2>
          <div>
            <label className="block text-sm font-medium text-gray-700 mb-1">Venue Name *</label>
            <input
              type="text"
              value={venueName}
              onChange={e => setVenueName(e.target.value)}
              required
              className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm"
              placeholder="e.g. Zagreb Circuit"
            />
          </div>
          <div className="grid grid-cols-2 gap-4">
            <div>
              <label className="block text-sm font-medium text-gray-700 mb-1">Address</label>
              <input
                type="text"
                value={venueAddress}
                onChange={e => setVenueAddress(e.target.value)}
                className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm"
              />
            </div>
            <div>
              <label className="block text-sm font-medium text-gray-700 mb-1">City</label>
              <input
                type="text"
                value={venueCity}
                onChange={e => setVenueCity(e.target.value)}
                className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm"
              />
            </div>
          </div>
          <div>
            <label className="block text-sm font-medium text-gray-700 mb-1">Timezone *</label>
            <select
              value={timezone}
              onChange={e => setTimezone(e.target.value)}
              className="w-full border border-gray-300 rounded-lg px-3 py-2 text-sm"
            >
              <option value="Europe/Zagreb">Europe/Zagreb (CET/CEST)</option>
              <option value="Europe/London">Europe/London (GMT/BST)</option>
              <option value="Europe/Berlin">Europe/Berlin (CET/CEST)</option>
              <option value="America/New_York">America/New_York (EST/EDT)</option>
              <option value="America/Los_Angeles">America/Los_Angeles (PST/PDT)</option>
              <option value="UTC">UTC</option>
            </select>
          </div>
        </div>

        <div className="bg-white rounded-xl border border-gray-200 p-6 space-y-4">
          <div className="flex items-center justify-between">
            <h2 className="text-lg font-semibold text-gray-900">Competition Classes</h2>
            <button type="button" onClick={addClassRow} className="text-blue-600 hover:text-blue-800 text-sm font-medium">
              + Add class
            </button>
          </div>
          <p className="text-sm text-gray-500">Define competition classes participants can register for (e.g. Stock, Modified, Open).</p>
          {classes.map((cls, i) => (
            <div key={i} className="flex gap-2">
              <input
                type="text"
                value={cls}
                onChange={e => updateClass(i, e.target.value)}
                placeholder={`Class ${i + 1} name`}
                className="flex-1 border border-gray-300 rounded-lg px-3 py-2 text-sm"
              />
              {classes.length > 1 && (
                <button type="button" onClick={() => removeClassRow(i)} className="text-red-400 hover:text-red-600 px-2">×</button>
              )}
            </div>
          ))}
        </div>

        <div className="flex gap-3 pb-8">
          <button
            type="submit"
            disabled={submitting}
            className="bg-blue-600 text-white px-6 py-2.5 rounded-lg font-medium hover:bg-blue-700 disabled:opacity-50"
          >
            {submitting ? 'Creating...' : 'Create Event'}
          </button>
          <Link href="/dashboard" className="border border-gray-300 text-gray-600 px-6 py-2.5 rounded-lg hover:bg-gray-50 inline-flex items-center">
            Cancel
          </Link>
        </div>
      </form>
    </div>
  );
}
