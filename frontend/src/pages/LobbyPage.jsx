import { useState, useEffect, useRef } from 'react';
import { useParams, useNavigate } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';
import { lobby as lobbyApi } from '../services/api';
import { getConnection, resetConnection } from '../services/signalr';

export default function LobbyPage() {
  const { id } = useParams();
  const { user } = useAuth();
  const navigate = useNavigate();
  const [lobbyData, setLobbyData] = useState(null);
  const [messages, setMessages] = useState([]);
  const [chatInput, setChatInput] = useState('');
  const [error, setError] = useState('');
  const connectionRef = useRef(null);

  useEffect(() => {
    let mounted = true;

    const setup = async () => {
      try {
        const data = await lobbyApi.get(id);
        if (mounted) setLobbyData(data);
      } catch {
        if (mounted) setError('Lobby not found');
        return;
      }

      const conn = getConnection();
      connectionRef.current = conn;

      conn.on('LobbyState', (state) => {
        if (mounted) setLobbyData(state);
      });

      conn.on('PlayerJoined', (username) => {
        if (mounted) {
          setMessages((prev) => [...prev, { system: true, text: `${username} joined the lobby` }]);
          lobbyApi.get(id).then((data) => mounted && setLobbyData(data));
        }
      });

      conn.on('PlayerLeft', (username) => {
        if (mounted) {
          setMessages((prev) => [...prev, { system: true, text: `${username} left the lobby` }]);
          lobbyApi.get(id).then((data) => mounted && setLobbyData(data));
        }
      });

      conn.on('ChatMessage', (username, message) => {
        if (mounted) setMessages((prev) => [...prev, { username, text: message }]);
      });

      conn.on('GameStarted', (gameInfo) => {
        if (mounted) navigate(`/game/${id}`, { state: gameInfo });
      });

      conn.on('Error', (msg) => {
        if (mounted) setError(msg);
      });

      if (conn.state === 'Disconnected') {
        await conn.start();
      }
      await conn.invoke('JoinLobby', id);
    };

    setup();

    return () => {
      mounted = false;
      if (connectionRef.current) {
        connectionRef.current.invoke('LeaveLobby', id).catch(() => {});
      }
    };
  }, [id, navigate]);

  const handleLeave = async () => {
    try {
      await lobbyApi.leave(id);
      resetConnection();
      navigate('/lobbies');
    } catch (err) {
      setError(err.message);
    }
  };

  const handleStart = async () => {
    try {
      await connectionRef.current.invoke('StartGame', id);
    } catch (err) {
      setError(err.message);
    }
  };

  const handleChat = (e) => {
    e.preventDefault();
    if (!chatInput.trim() || !connectionRef.current) return;
    connectionRef.current.invoke('SendMessage', id, chatInput);
    setChatInput('');
  };

  if (error && !lobbyData) return <div className="error-page">{error}</div>;
  if (!lobbyData) return <div className="loading">Loading lobby...</div>;

  const isHost = lobbyData.hostId === user.userId;
  const canStart = isHost && lobbyData.players.length === 4;

  return (
    <div className="lobby-page">
      <div className="lobby-header">
        <h1>{lobbyData.name}</h1>
        <div className="lobby-code-display">
          Invite Code: <strong>{lobbyData.code}</strong>
        </div>
      </div>

      {error && <div className="error">{error}</div>}

      <div className="lobby-body">
        <div className="players-section">
          <h2>Players ({lobbyData.players.length}/4)</h2>
          <div className="seat-grid">
            {[0, 1, 2, 3].map((seat) => {
              const player = lobbyData.players.find((p) => p.seat === seat);
              return (
                <div key={seat} className={`seat ${player ? 'occupied' : 'empty'}`}>
                  <div className="seat-number">Seat {seat + 1}</div>
                  <div className="seat-player">
                    {player ? player.username : 'Waiting...'}
                    {player && player.userId === lobbyData.hostId && <span className="host-badge">HOST</span>}
                  </div>
                </div>
              );
            })}
          </div>

          <div className="lobby-buttons">
            {canStart && <button onClick={handleStart} className="btn-start">Start Game</button>}
            <button onClick={handleLeave} className="btn-secondary">Leave Lobby</button>
          </div>
        </div>

        <div className="chat-section">
          <h2>Chat</h2>
          <div className="chat-messages">
            {messages.map((msg, i) => (
              <div key={i} className={`chat-msg ${msg.system ? 'system' : ''}`}>
                {msg.system ? (
                  <em>{msg.text}</em>
                ) : (
                  <>
                    <strong>{msg.username}:</strong> {msg.text}
                  </>
                )}
              </div>
            ))}
          </div>
          <form onSubmit={handleChat} className="chat-input">
            <input
              type="text"
              placeholder="Type a message..."
              value={chatInput}
              onChange={(e) => setChatInput(e.target.value)}
            />
            <button type="submit">Send</button>
          </form>
        </div>
      </div>
    </div>
  );
}
