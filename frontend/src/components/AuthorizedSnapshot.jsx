import { useEffect, useState } from 'react';
import { monitoringApi } from '../api/client';

export function AuthorizedSnapshot({ snapshotUrl, alt = 'Violation snapshot' }) {
  const [objectUrl, setObjectUrl] = useState(null);
  const [failed, setFailed] = useState(false);
  const [zoomOpen, setZoomOpen] = useState(false);

  useEffect(() => {
    let active = true;
    let createdUrl = null;
    setFailed(false);
    setObjectUrl(null);

    if (!snapshotUrl) return undefined;

    monitoringApi
      .fetchSnapshotBlobUrl(snapshotUrl)
      .then((url) => {
        if (!active) {
          URL.revokeObjectURL(url);
          return;
        }
        createdUrl = url;
        setObjectUrl(url);
      })
      .catch(() => {
        if (active) setFailed(true);
      });

    return () => {
      active = false;
      if (createdUrl) {
        URL.revokeObjectURL(createdUrl);
      }
    };
  }, [snapshotUrl]);

  if (!snapshotUrl) return <span style={{ color: 'var(--text-muted)' }}>—</span>;
  if (failed) return <span style={{ color: 'var(--text-muted)', fontSize: '0.8rem' }}>Unavailable</span>;
  if (!objectUrl) return <span style={{ color: 'var(--text-muted)', fontSize: '0.8rem' }}>Loading...</span>;

  return (
    <>
      <button
        type="button"
        className="snapshot-thumb-btn"
        onClick={() => setZoomOpen(true)}
        title="Click to inspect captured camera snapshot"
      >
        <img src={objectUrl} alt={alt} className="snapshot-thumb" />
      </button>

      {zoomOpen && (
        <div className="modal-backdrop" onClick={() => setZoomOpen(false)}>
          <div className="modal" style={{ maxWidth: '580px' }} onClick={(e) => e.stopPropagation()}>
            <div className="modal-header">
              <h2>Captured Violation Snapshot</h2>
              <button type="button" className="btn btn-outline btn-sm" onClick={() => setZoomOpen(false)}>
                Close
              </button>
            </div>
            <img
              src={objectUrl}
              alt={alt}
              style={{ width: '100%', borderRadius: '10px', border: '1px solid var(--border)' }}
            />
          </div>
        </div>
      )}
    </>
  );
}
