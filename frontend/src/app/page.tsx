'use client';

import { useState, useEffect } from 'react';
import Link from 'next/link';
import { events, EventSummary, statusLabel } from '@/lib/api';

const EVENT_TYPES = ['rally', 'autocross', 'hillclimb', 'trackday', 'other'];

export default function HomePage() {
  const [items, setItems] = useState<EventSummary[]>([]);
  const [page, setPage] = useState(1);
  const [totalPages, setTotalPages] = useState(1);
  const [loading, setLoading] = useState(true);
  const [eventType, setEventType] = useState('');
  const [location, setLocation] = useState('');

  const fetchEvents = async (p = 1, et = '', loc = '') => {
    setLoading(true);
    try {
      const res = await events.list({ page: p, limit: 12, eventType: et || undefined, location: loc || undefined });
      setItems(res.items);
      setTotalPages(res.totalPages);
      setPage(p);
    } catch {}
    setLoading(false);
  };

  useEffect(() => { fetchEvents(); }, []);

  const handleFilter = (e: React.FormEvent) => {
    e.preventDefault();
    fetchEvents(1, eventType, location);
  };

  return (
    <div>
      <div className="mb-8">
        <h1 className="text-3xl font-bold text-gray-900 mb-2">Upcoming Events</h1>
        <p className="text-gray-600">Find and register for amateur motorsport competitions</p>
      </div>

      <form onSubmit={handleFilter} className="flex gap-4 mb-8 flex-wrap">
        <select
          value={eventType}
          onChange={e => setEventType(e.target.value)}
          className="border border-gray-300 rounded-lg px-3 py-2 text-sm"
        >
          <option value="">All Types</option>
          {EVENT_TYPES.map(t => (
            <option key={t} value={t}>{t.charAt(0).toUpperCase() + t.slice(1)}</option>
          ))}
        </select>
        <input
          type="text"
          placeholder="Search location..."
          value={location}
          onChange={e => setLocation(e.target.value)}
          className="border border-gray-300 rounded-lg px-3 py-2 text-sm w-56"
        />
        <button type="submit" className="bg-blue-600 text-white px-4 py-2 rounded-lg text-sm hover:bg-blue-700">
          Filter
        </button>
      </form>

      {loading ? (
        <div className="text-center py-12 text-gray-500">Loading events...</div>
      ) : items.length === 0 ? (
        <div className="text-center py-12 text-gray-500">No events found.</div>
      ) : (
        <>
          <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-6">
            {items.map(ev => (
              <Link key={ev.id} href={`/events/${ev.id}`} className="block">
                <div className="bg-white rounded-xl border border-gray-200 p-6 hover:shadow-md transition-shadow">
                  <div className="flex justify-between items-start mb-2">
                    <span className="text-xs font-semibold uppercase tracking-wide text-blue-600 bg-blue-50 px-2 py-0.5 rounded">
                      {ev.eventType}
                    </span>
                    <StatusBadge status={ev.status} />
                  </div>
                  <h2 className="text-lg font-semibold text-gray-900 mt-2 mb-1">{ev.name}</h2>
                  <p className="text-sm text-gray-500 mb-3">
                    {new Date(ev.startsAt).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric' })}
                  </p>
                  <p className="text-sm text-gray-600">{ev.venueName}</p>
                  <p className="text-xs text-gray-400">{ev.venueAddress}</p>
                  <div className="mt-4 flex justify-between items-center text-xs text-gray-500">
                    <span>{ev.confirmedCount} / {ev.maxCapacity} confirmed</span>
                    <span className="text-blue-600 font-medium">View →</span>
                  </div>
                </div>
              </Link>
            ))}
          </div>

          {totalPages > 1 && (
            <div className="flex justify-center gap-2 mt-8">
              <button
                onClick={() => fetchEvents(page - 1, eventType, location)}
                disabled={page === 1}
                className="px-3 py-1 border rounded text-sm disabled:opacity-40"
              >
                Previous
              </button>
              <span className="px-3 py-1 text-sm text-gray-600">Page {page} of {totalPages}</span>
              <button
                onClick={() => fetchEvents(page + 1, eventType, location)}
                disabled={page === totalPages}
                className="px-3 py-1 border rounded text-sm disabled:opacity-40"
              >
                Next
              </button>
            </div>
          )}
        </>
      )}
    </div>
  );
}

function StatusBadge({ status }: { status: string }) {
  const colors: Record<string, string> = {
    published: 'bg-green-100 text-green-700',
    registrationopen: 'bg-green-100 text-green-700',
    registration_open: 'bg-green-100 text-green-700',
    registrationclosed: 'bg-gray-100 text-gray-600',
    registration_closed: 'bg-gray-100 text-gray-600',
    resultspublished: 'bg-purple-100 text-purple-700',
    results_published: 'bg-purple-100 text-purple-700',
    cancelled: 'bg-red-100 text-red-700',
    draft: 'bg-yellow-100 text-yellow-700',
  };
  return (
    <span className={`text-xs font-medium px-2 py-0.5 rounded ${colors[status.toLowerCase()] || 'bg-gray-100 text-gray-600'}`}>
      {statusLabel(status)}
    </span>
  );
}
