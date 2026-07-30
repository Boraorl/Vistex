"use client";

import { canEmbedLiveWatch, type LiveWatchTarget } from "@/lib/liveWatch";
import { formatTrTimeWithZone } from "@/lib/trTime";

type Props = {
  open: boolean;
  title: string;
  watch: LiveWatchTarget | null;
  loading: boolean;
  error: string | null;
  onClose: () => void;
};

export function CalendarLiveWatchModal({
  open,
  title,
  watch,
  loading,
  error,
  onClose,
}: Props) {
  if (!open) return null;

  const onAir = watch?.isLiveNow === true;
  const embed = watch != null && canEmbedLiveWatch(watch);
  const scheduledMs = watch?.scheduledStart ? Date.parse(watch.scheduledStart) : NaN;
  const waitingRoom =
    embed &&
    watch != null &&
    watch.isLiveNow === false &&
    !Number.isNaN(scheduledMs) &&
    scheduledMs > Date.now();
  const noActiveStream =
    watch != null &&
    !embed &&
    (watch.isLiveNow === false || watch.kind === "channel");

  return (
    <div className="calendar-live-modal" role="dialog" aria-modal="true" aria-label="Live coverage">
      <button type="button" className="calendar-live-modal__backdrop" onClick={onClose} aria-label="Close" />
      <div className="calendar-live-modal__panel">
        <header className="calendar-live-modal__head">
          <div>
            <p className="calendar-live-modal__eyebrow">
              {loading
                ? "Loading…"
                : watch
                  ? onAir
                    ? `Live · ${watch.sourceName}`
                    : `Watch · ${watch.sourceName}`
                  : "Watch"}
            </p>
            <h3 className="calendar-live-modal__title">{title}</h3>
          </div>
          <button type="button" className="calendar-live-modal__close" onClick={onClose}>
            Close
          </button>
        </header>

        {loading ? <div className="calendar-live-modal__empty">Finding stream…</div> : null}

        {!loading && watch ? (
          <>
            {waitingRoom ? (
              <p className="calendar-live-modal__waiting">
                {watch.scheduledStart
                  ? `Stream not started yet — scheduled ${formatTrTimeWithZone(watch.scheduledStart)}. Waiting room is open.`
                  : "Stream not started yet — waiting room is open. You can stay here until it goes live."}
              </p>
            ) : null}
            {noActiveStream ? (
              <div className="calendar-live-modal__empty">
                No live stream on {watch.sourceName} right now.
                {watch.sourceUrl ? " Open the source channel to check for a recording." : null}
              </div>
            ) : null}
            {embed ? (
              <div className="calendar-live-modal__frame">
                <iframe
                  key={watch.embedUrl}
                  src={watch.embedUrl}
                  title={`${watch.sourceName} live stream`}
                  allow="accelerometer; autoplay; clipboard-write; encrypted-media; gyroscope; picture-in-picture; web-share"
                  allowFullScreen
                  referrerPolicy="strict-origin-when-cross-origin"
                />
              </div>
            ) : null}
            {watch.videoTitle ? (
              <p className="calendar-live-modal__hint">{watch.videoTitle}</p>
            ) : null}
            {watch.sourceUrl ? (
              <a
                className="calendar-live-modal__external"
                href={watch.sourceUrl}
                target="_blank"
                rel="noopener noreferrer"
              >
                Open source ↗
              </a>
            ) : null}
          </>
        ) : null}

        {!loading && !watch ? (
          <div className="calendar-live-modal__empty">{error ?? "No live stream found."}</div>
        ) : null}
      </div>
    </div>
  );
}
