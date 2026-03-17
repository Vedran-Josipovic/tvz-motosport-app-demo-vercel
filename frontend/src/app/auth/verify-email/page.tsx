'use client';

import { useEffect, useState } from 'react';
import { useSearchParams } from 'next/navigation';
import Link from 'next/link';
import { auth, ApiError } from '@/lib/api';
import { Suspense } from 'react';

function VerifyEmailContent() {
  const searchParams = useSearchParams();
  const token = searchParams.get('token');
  const [status, setStatus] = useState<'loading' | 'success' | 'error'>('loading');
  const [message, setMessage] = useState('');

  useEffect(() => {
    if (!token) { setStatus('error'); setMessage('No token provided.'); return; }
    auth.verifyEmail(token)
      .then(() => setStatus('success'))
      .catch((err: ApiError) => { setStatus('error'); setMessage(err.message); });
  }, [token]);

  return (
    <div className="max-w-md mx-auto mt-8">
      <div className="bg-white rounded-xl border border-gray-200 p-8 text-center">
        {status === 'loading' && <p className="text-gray-600">Verifying your email...</p>}
        {status === 'success' && (
          <>
            <div className="text-4xl mb-4">✅</div>
            <h2 className="text-xl font-bold text-gray-900 mb-2">Email verified!</h2>
            <p className="text-gray-600 text-sm mb-4">Your account is now active.</p>
            <Link href="/auth/login" className="bg-blue-600 text-white px-6 py-2 rounded-lg text-sm hover:bg-blue-700">
              Sign in
            </Link>
          </>
        )}
        {status === 'error' && (
          <>
            <div className="text-4xl mb-4">❌</div>
            <h2 className="text-xl font-bold text-gray-900 mb-2">Verification failed</h2>
            <p className="text-gray-600 text-sm">{message || 'This link is invalid or has expired.'}</p>
            <Link href="/auth/register" className="mt-4 inline-block text-blue-600 text-sm hover:underline">
              Register again
            </Link>
          </>
        )}
      </div>
    </div>
  );
}

export default function VerifyEmailPage() {
  return (
    <Suspense fallback={<div className="text-center py-12">Loading...</div>}>
      <VerifyEmailContent />
    </Suspense>
  );
}
