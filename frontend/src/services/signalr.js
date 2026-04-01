import * as signalR from '@microsoft/signalr';

let connection = null;

export function getConnection() {
  if (connection) return connection;

  const token = localStorage.getItem('token');
  connection = new signalR.HubConnectionBuilder()
    .withUrl('http://localhost:5000/gamehub', {
      accessTokenFactory: () => token,
    })
    .withAutomaticReconnect()
    .build();

  return connection;
}

export function resetConnection() {
  if (connection) {
    connection.stop();
    connection = null;
  }
}
