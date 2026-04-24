import { useState, useEffect } from 'react';
import { useAuth } from '../context/AuthContext';
import { lobby as lobbyApi } from '../services/api';
import { useNavigate } from 'react-router-dom';

export default function LobbyListPage() {
  const [lobbies, setLobbies] = useState([]);
  const [newName, setNewName] = useState('');
  const [isPrivate, setIsPrivate] = useState(false);
  const [joinCode, setJoinCode] = useState('');
  const [error, setError] = useState('');
  const { user, logout } = useAuth();
  const navigate = useNavigate();

  const fetchLobbies = async () => {
    try {
      const data = await lobbyApi.list();
      setLobbies(data);
    } catch {
      setError('Failed to load lobbies');
    }
  };

  useEffect(() => {
    fetchLobbies();
    const interval = setInterval(fetchLobbies, 5000);
    return () => clearInterval(interval);
  }, []);

  const handleCreate = async (e) => {
    e.preventDefault();
    if (!newName.trim()) return;
    try {
      const data = await lobbyApi.create(newName, isPrivate);
      navigate(`/lobby/${data.id}`);
    } catch (err) {
      setError(err.message);
    }
  };

  const handleJoin = async (e) => {
    e.preventDefault();
    if (!joinCode.trim()) return;
    try {
      const data = await lobbyApi.join(joinCode.toUpperCase());
      navigate(`/lobby/${data.id}`);
    } catch (err) {
      setError(err.message);
    }
  };

  const handleJoinLobby = async (code) => {
    try {
      const data = await lobbyApi.join(code);
      navigate(`/lobby/${data.id}`);
    } catch (err) {
      setError(err.message);
    }
  };

  return (
    <div className="lobby-list-page">
      <header className="top-bar">
        <h1>Card Game</h1>
        <div className="user-info">
          <span>Welcome, {user.username}</span>
          <button onClick={logout} className="btn-secondary">Logout</button>
        </div>
      </header>

      <div className="lobby-content">
        <div className="lobby-actions">
          <div className="action-card">
            <h3>Create Lobby</h3>
            <form onSubmit={handleCreate}>
              <input
                type="text"
                placeholder="Lobby name"
                value={newName}
                onChange={(e) => setNewName(e.target.value)}
                required
              />
              <label className="private-toggle">
                <input
                  type="checkbox"
                  checked={isPrivate}
                  onChange={(e) => setIsPrivate(e.target.checked)}
                />
                Private (invite code only)
              </label>
              <button type="submit">Create</button>
            </form>
          </div>

          <div className="action-card">
            <h3>Join by Code</h3>
            <form onSubmit={handleJoin}>
              <input
                type="text"
                placeholder="Enter code"
                value={joinCode}
                onChange={(e) => setJoinCode(e.target.value)}
                maxLength={6}
                required
              />
              <button type="submit">Join</button>
            </form>
          </div>
        </div>

        {error && <div className="error">{error}</div>}

        <h2>Open Lobbies</h2>
        <div className="lobby-grid">
          {lobbies.length === 0 && <p className="no-lobbies">No open lobbies. Create one!</p>}
          {lobbies.map((l) => (
            <div key={l.id} className="lobby-card">
              <h3>{l.name}</h3>
              <p className="lobby-code">Code: {l.code}</p>
              <p className="player-count">{l.players.length}/4 players</p>
              <div className="player-list">
                {l.players.map((p) => (
                  <span key={p.userId} className="player-tag">{p.username}</span>
                ))}
              </div>
              {l.players.length < 4 && (
                <button onClick={() => handleJoinLobby(l.code)}>Join</button>
              )}
            </div>
          ))}
        </div>
      </div>
    </div>
  );
}
