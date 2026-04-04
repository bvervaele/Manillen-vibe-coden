import * as signalR from '@microsoft/signalr';

let connection = null;
let startPromise = null;

export function getConnection() {
  if (connection) return connection;

  connection = new signalR.HubConnectionBuilder()
    .withUrl('http://localhost:5000/gamehub', {
      accessTokenFactory: () => sessionStorage.getItem('token'),
    })
    .withAutomaticReconnect()
    .build();

  return connection;
}

/**
 * Ensures the connection is in the Connected state.
 * Handles all transitional states safely.
 */
export async function ensureConnected() {
  const conn = getConnection();

  if (conn.state === 'Connected') return conn;

  if (conn.state === 'Connecting' || conn.state === 'Reconnecting') {
    // Already starting — wait for it
    if (startPromise) {
      await startPromise;
      return conn;
    }
  }

  if (conn.state === 'Disconnected') {
    startPromise = conn.start();
    try {
      await startPromise;
    } finally {
      startPromise = null;
    }
  }

  return conn;
}

/**
 * Remove all handlers for the given event names.
 */
export function clearHandlers(eventNames) {
  if (!connection) return;
  for (const name of eventNames) {
    connection.off(name);
  }
}

export function resetConnection() {
  startPromise = null;
  if (connection) {
    connection.stop();
    connection = null;
  }
}
