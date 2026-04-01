import { useState, useEffect, useRef } from 'react';
import { useParams, useLocation, useNavigate } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';
import { lobby as lobbyApi } from '../services/api';
import { getConnection } from '../services/signalr';
import PlayingCard from '../components/PlayingCard';

export default function GamePage() {
  const { id: lobbyId } = useParams();
  const location = useLocation();
  const navigate = useNavigate();
  const { user } = useAuth();

  const [gameInfo, setGameInfo] = useState(location.state || null);
  const [players, setPlayers] = useState([]);
  const [myHand, setMyHand] = useState([]);
  const [mySeat, setMySeat] = useState(-1);
  const [currentTrick, setCurrentTrick] = useState([]);
  const [currentPlayer, setCurrentPlayer] = useState(0);
  const [scores, setScores] = useState({});
  const [gameOver, setGameOver] = useState(false);
  const [lastTrick, setLastTrick] = useState(null);
  const [error, setError] = useState('');
  const connectionRef = useRef(null);

  useEffect(() => {
    let mounted = true;

    const setup = async () => {
      const data = await lobbyApi.get(lobbyId);
      const myPlayer = data.players.find((p) => p.userId === user.userId);
      if (mounted) {
        setPlayers(data.players);
        setMySeat(myPlayer?.seat ?? -1);
      }

      const conn = getConnection();
      connectionRef.current = conn;

      conn.on('HandsDealt', (hands) => {
        if (mounted && myPlayer) {
          setMyHand(hands[myPlayer.seat] || []);
        }
      });

      conn.on('CardPlayed', ({ seat, card }) => {
        if (mounted) {
          setCurrentTrick((prev) => [...prev, { seat, card }]);
        }
      });

      conn.on('NextTurn', (seat) => {
        if (mounted) setCurrentPlayer(seat);
      });

      conn.on('TrickComplete', ({ winnerSeat, points, scores: newScores }) => {
        if (mounted) {
          setScores(newScores);
          const winner = data.players.find((p) => p.seat === winnerSeat);
          setLastTrick(`${winner?.username || 'Player'} won the trick (+${points} pts)`);
          setTimeout(() => {
            if (mounted) {
              setCurrentTrick([]);
              setLastTrick(null);
            }
          }, 2000);
        }
      });

      conn.on('GameOver', ({ scores: finalScores }) => {
        if (mounted) {
          setScores(finalScores);
          setGameOver(true);
        }
      });

      conn.on('GameStarted', (info) => {
        if (mounted) {
          setGameInfo(info);
          setCurrentPlayer(info.currentPlayerSeat);
        }
      });

      conn.on('Error', (msg) => {
        if (mounted) setError(msg);
        setTimeout(() => mounted && setError(''), 3000);
      });

      if (conn.state === 'Disconnected') {
        await conn.start();
      }
      await conn.invoke('JoinLobby', lobbyId);
    };

    setup();
    return () => { mounted = false; };
  }, [lobbyId, user.userId]);

  const playCard = async (card) => {
    if (mySeat !== currentPlayer) return;
    try {
      await connectionRef.current.invoke('PlayCard', lobbyId, JSON.stringify(card));
      setMyHand((prev) => prev.filter((c) => !(c.suit === card.suit && c.rank === card.rank)));
    } catch (err) {
      setError(err.message);
    }
  };

  const getPlayerPosition = (seat) => {
    const positions = ['bottom', 'left', 'top', 'right'];
    const offset = (seat - mySeat + 4) % 4;
    return positions[offset];
  };

  const trumpNames = ['Hearts', 'Diamonds', 'Clubs', 'Spades'];

  if (!gameInfo) return <div className="loading">Waiting for game to start...</div>;

  return (
    <div className="game-page">
      <div className="game-info-bar">
        <span>Trump: <strong className={`trump-${gameInfo.trump?.toLowerCase()}`}>{gameInfo.trump}</strong></span>
        <span>Round {gameInfo.round || 1}</span>
        {lastTrick && <span className="trick-result">{lastTrick}</span>}
        {error && <span className="error">{error}</span>}
      </div>

      <div className="game-table">
        {players.map((p) => {
          const pos = getPlayerPosition(p.seat);
          const trickCard = currentTrick.find((t) => t.seat === p.seat);
          const isCurrentPlayer = p.seat === currentPlayer;

          return (
            <div key={p.seat} className={`player-position ${pos}`}>
              <div className={`player-label ${isCurrentPlayer ? 'active' : ''}`}>
                {p.username}
                {isCurrentPlayer && <span className="turn-indicator"> (playing)</span>}
                <div className="player-score">{scores[p.seat] || 0} pts</div>
              </div>
              {trickCard && (
                <div className="trick-card">
                  <PlayingCard card={trickCard.card} small />
                </div>
              )}
            </div>
          );
        })}

        <div className="table-center">
          {currentTrick.length === 0 && !gameOver && (
            <div className="table-text">
              {currentPlayer === mySeat ? 'Your turn!' : `Waiting for player...`}
            </div>
          )}
        </div>
      </div>

      <div className="my-hand">
        {myHand.map((card, i) => (
          <PlayingCard
            key={`${card.suit}-${card.rank}`}
            card={card}
            onClick={() => playCard(card)}
            playable={mySeat === currentPlayer}
          />
        ))}
      </div>

      {gameOver && (
        <div className="game-over-overlay">
          <div className="game-over-card">
            <h2>Game Over!</h2>
            <div className="final-scores">
              {players
                .sort((a, b) => (scores[b.seat] || 0) - (scores[a.seat] || 0))
                .map((p, i) => (
                  <div key={p.seat} className={`score-row ${i === 0 ? 'winner' : ''}`}>
                    <span>{i === 0 ? '🏆 ' : ''}{p.username}</span>
                    <span>{scores[p.seat] || 0} pts</span>
                  </div>
                ))}
            </div>
            <button onClick={() => navigate('/lobbies')}>Back to Lobbies</button>
          </div>
        </div>
      )}
    </div>
  );
}
