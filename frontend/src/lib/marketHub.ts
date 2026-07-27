"use client";

import {
  HubConnection,
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from "@microsoft/signalr";
import { getApiBaseUrl } from "@/lib/api";

let connection: HubConnection | null = null;
let startPromise: Promise<HubConnection> | null = null;
let subscribers = 0;
let stopTimer: ReturnType<typeof setTimeout> | null = null;

function isBenignStartError(error: unknown): boolean {
  const message = error instanceof Error ? error.message : String(error);
  return (
    message.includes("stopped during negotiation") ||
    message.includes("AbortError") ||
    message.includes("Invocation canceled") ||
    message.includes("The connection is being terminated")
  );
}

function buildConnection(): HubConnection {
  return new HubConnectionBuilder()
    .withUrl(`${getApiBaseUrl()}/hubs/market`)
    .withAutomaticReconnect([0, 2000, 5000, 10000])
    .configureLogging(LogLevel.None)
    .build();
}

/**
 * Shared SignalR hub. React Strict Mode double-mounts effects; a short
 * delayed teardown avoids "stopped during negotiation" console overlays.
 */
export async function acquireMarketHub(): Promise<HubConnection | null> {
  subscribers += 1;

  if (stopTimer) {
    clearTimeout(stopTimer);
    stopTimer = null;
  }

  if (connection?.state === HubConnectionState.Connected) {
    return connection;
  }

  if (startPromise) {
    try {
      return await startPromise;
    } catch {
      return null;
    }
  }

  const next = buildConnection();
  connection = next;
  startPromise = next
    .start()
    .then(() => next)
    .catch((error: unknown) => {
      if (connection === next) {
        connection = null;
      }
      startPromise = null;
      if (!isBenignStartError(error)) {
        console.warn("SignalR hub unavailable, using HTTP polling", error);
      }
      throw error;
    });

  try {
    return await startPromise;
  } catch {
    return null;
  }
}

export function releaseMarketHub(): void {
  subscribers = Math.max(0, subscribers - 1);
  if (subscribers > 0) {
    return;
  }

  stopTimer = setTimeout(() => {
    stopTimer = null;
    if (subscribers > 0) {
      return;
    }

    const current = connection;
    connection = null;
    startPromise = null;
    if (current) {
      void current.stop().catch(() => {
        // Ignore teardown races from Strict Mode / navigation.
      });
    }
  }, 5_000);
}

export function onHubEvent<T>(
  connection: HubConnection,
  eventName: string,
  handler: (payload: T) => void,
): () => void {
  const wrapped = (payload: T) => handler(payload);
  connection.on(eventName, wrapped);
  return () => {
    connection.off(eventName, wrapped);
  };
}
