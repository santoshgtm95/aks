import { useEffect, useRef } from "react";
import { pollAPI, ownChanges } from "../services/api";

/**
 * Custom hook to subscribe to live updates from the backend using long polling.
 * @param onDataChanged Callback function to trigger data refresh.
 * @param enabled Whether long polling is active (e.g. only when authenticated).
 */
export function useLongPoll(onDataChanged: () => void, enabled = true) {
  const onDataChangedRef = useRef(onDataChanged);
  onDataChangedRef.current = onDataChanged;

  useEffect(() => {
    if (!enabled) return;

    let isMounted = true;
    let lastVersion = 0;
    let abortController: AbortController | null = null;
    let timeoutId: number | null = null;
    let refreshTimer: number | null = null;
    let pendingWhileHidden = false;
    // Versions seen since the last refresh; unknownChange = a jump we can't itemise (e.g. server restart)
    let pendingVersions: number[] = [];
    let unknownChange = false;

    // Hidden tabs defer the refresh until visible again, and bursts of changes are
    // coalesced, so one save doesn't make every open tab re-fetch everything at once.
    const requestRefresh = () => {
      if (document.hidden) {
        pendingWhileHidden = true;
        return;
      }
      if (refreshTimer) window.clearTimeout(refreshTimer);
      refreshTimer = window.setTimeout(() => {
        refreshTimer = null;
        if (!isMounted) return;
        // Our own save's response may still be on its way; wait so we know whether the change was ours
        if (ownChanges.inFlight > 0) {
          requestRefresh();
          return;
        }
        // Changes made only by this tab's own saves: the page already reloaded after saving
        const foreign = unknownChange || pendingVersions.some((v) => !ownChanges.versions.has(v));
        pendingVersions = [];
        unknownChange = false;
        if (foreign) onDataChangedRef.current();
      }, 300);
    };

    const onVisibilityChange = () => {
      if (!document.hidden && pendingWhileHidden) {
        pendingWhileHidden = false;
        requestRefresh();
      }
    };
    document.addEventListener("visibilitychange", onVisibilityChange);

    const poll = async () => {
      if (!isMounted) return;

      try {
        // If we don't have a token, don't poll (wait and retry later)
        const token = localStorage.getItem("token");
        if (!token) {
          timeoutId = window.setTimeout(poll, 5000);
          return;
        }

        // Initialize version if it's 0
        if (lastVersion === 0) {
          const versionRes = await pollAPI.getVersion();
          lastVersion = versionRes.version;
        }

        abortController = new AbortController();

        const result = await pollAPI.getChanges(
          lastVersion,
          abortController.signal,
        );

        if (!isMounted) return;

        if (result.changed) {
          const gap = result.version - lastVersion;
          if (gap > 0 && gap <= 1000) {
            for (let v = lastVersion + 1; v <= result.version; v++) pendingVersions.push(v);
          } else {
            unknownChange = true;
          }
          requestRefresh();
        }

        lastVersion = result.version;

        // Poll again immediately
        poll();
      } catch (err: any) {
        if (!isMounted) return;

        // If it was aborted, don't retry immediately as it means we are unmounting or re-entering
        if (
          err.name === "CanceledError" ||
          err.name === "AbortError" ||
          axiosIsCancel(err)
        ) {
          return;
        }

        console.warn(
          "Long poll connection failed, retrying in 3 seconds...",
          err,
        );
        // Wait 3 seconds before retrying to prevent rapid loop on server/network errors
        timeoutId = window.setTimeout(poll, 3000);
      }
    };

    poll();

    return () => {
      isMounted = false;
      document.removeEventListener("visibilitychange", onVisibilityChange);
      if (refreshTimer) {
        window.clearTimeout(refreshTimer);
      }
      if (abortController) {
        abortController.abort();
      }
      if (timeoutId) {
        window.clearTimeout(timeoutId);
      }
    };
  }, [enabled]);
}

// Helper to check if it's an axios cancellation
function axiosIsCancel(value: any): boolean {
  return !!(value && value.__CANCEL__);
}
