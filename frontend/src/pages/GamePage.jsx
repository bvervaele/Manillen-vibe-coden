import { useState, useEffect, useRef } from 'react';
import { useParams, useLocation, useNavigate } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';
import { lobby as lobbyApi } from '../services/api';
import { getConnection, ensureConnected, clearHandlers } from '../services/signalr';
import PlayingCard from '../components/PlayingCard';

const SUIT_NAMES = ['Hearts', 'Diamonds', 'Clubs', 'Spades'];
const SUIT_SYMBOLS = { Hearts: '\u2665', Diamonds: '\u2666', Clubs: '\u2663', Spades: '\u2660' };

export default function GamePage() {
  const { id: lobbyId } = useParams();
  const location = useLocation();
  const navigate = useNavigate();
  const { user } = useAuth();

  const [players, setPlayers] = useState([]);
  const [myHand, setMyHand] = useState([]);
  const [mySeat, setMySeat] = useState(-1);
  const [currentTrick, setCurrentTrick] = useState([]);
  const [currentPlayer, setCurrentPlayer] = useState(-1);
  const [scores, setScores] = useState({ 0: 0, 1: 0 });
  const [roundScores, setRoundScores] = useState({ 0: 0, 1: 0 });
  const [trump, setTrump] = useState(null);
  const [round, setRound] = useState(1);
  const [dealerSeat, setDealerSeat] = useState(0);
  const [waitingForTrump, setWaitingForTrump] = useState(false);
  const [gameOver, setGameOver] = useState(null);
  const [lastTrick, setLastTrick] = useState(null);
  const [lastTrickData, setLastTrickData] = useState(null);
  const [showLastTrick, setShowLastTrick] = useState(false);
  const [roundOver, setRoundOver] = useState(null);
  const [error, setError] = useState('');
  const [playLocked, setPlayLocked] = useState(false);
  const connectionRef = useRef(null);
  const playersRef = useRef([]);

  useEffect(() => {
    playersRef.current = players;
  }, [players]);

  useEffect(() => {
    let mounted = true;

    const setup = async () => {
      const data = await lobbyApi.get(lobbyId);
      const myPlayer = data.players.find((p) => p.userId === user.userId);
      if (mounted) {
        setPlayers(data.players);
        playersRef.current = data.players;
        setMySeat(myPlayer?.seat ?? -1);
      }

      const conn = getConnection();
      connectionRef.current = conn;

      // Clear any stale handlers from previous pages
      clearHandlers(['NewRound', 'HandsDealt', 'ChooseTrumpRequest', 'TrumpChosen', 'CardPlayed', 'NextTurn', 'TrickComplete', 'RoundOver', 'GameOver', 'ReturnedToLobby', 'LobbyState', 'PlayerJoined', 'PlayerLeft', 'ChatMessage', 'GameStarted', 'GameState', 'MyHand', 'Error']);

      // Full state sync — handles page load / reconnect
      conn.on('GameState', (state) => {
        if (!mounted) return;
        setRound(state.round);
        setDealerSeat(state.dealerSeat);
        setScores(state.scores);
        if (state.roundScores) setRoundScores(state.roundScores);
        setCurrentPlayer(state.currentPlayerSeat);
        setWaitingForTrump(state.waitingForTrump);
        if (state.trump) setTrump(state.trump);
        if (state.currentTrick?.length > 0) setCurrentTrick(state.currentTrick);
      });

      conn.on('MyHand', (hand) => {
        if (mounted) setMyHand(hand);
      });

      conn.on('NewRound', ({ round: r, dealerSeat: ds, scores: s }) => {
        if (mounted) {
          setRound(r);
          setDealerSeat(ds);
          setScores(s);
          setRoundScores({ 0: 0, 1: 0 });
          setTrump(null);
          setCurrentTrick([]);
          setLastTrick(null);
          setLastTrickData(null);
          setShowLastTrick(false);
          setRoundOver(null);
          setCurrentPlayer(-1);
        }
      });

      conn.on('HandsDealt', (hands) => {
        if (mounted && myPlayer) {
          setMyHand(hands[myPlayer.seat] || []);
        }
      });

      conn.on('ChooseTrumpRequest', ({ dealerSeat: ds }) => {
        if (mounted) {
          setWaitingForTrump(true);
          setDealerSeat(ds);
        }
      });

      conn.on('TrumpChosen', ({ trump: t, trumpSuit, chosenBy, currentPlayerSeat }) => {
        if (mounted) {
          setTrump(t);
          setWaitingForTrump(false);
          setCurrentPlayer(currentPlayerSeat);
        }
      });

      conn.on('CardPlayed', ({ seat, card }) => {
        if (!mounted) return;
        setCurrentTrick((prev) => [...prev, { seat, card }]);
        // Remove the card from our hand if we played it
        if (myPlayer && seat === myPlayer.seat) {
          setMyHand((prev) => prev.filter((c) => !(c.suit === card.suit && c.rank === card.rank)));
          setPlayLocked(false);
        }
      });

      conn.on('NextTurn', (seat) => {
        if (mounted) setCurrentPlayer(seat);
      });

      conn.on('TrickComplete', ({ winnerSeat, winnerTeam, points, roundScores: newRoundScores, scores: newScores, isLastTrick, trickNumber, cards }) => {
        if (!mounted) return;
        setScores(newScores);
        if (newRoundScores) setRoundScores(newRoundScores);
        const winner = playersRef.current.find((p) => p.seat === winnerSeat);
        const teamLabel = winnerTeam === 0 ? 'Team 1' : 'Team 2';
        setLastTrick(`${winner?.username || 'Player'} won trick ${trickNumber} for ${teamLabel} (+${points} pts)`);
        setLastTrickData({
          cards: cards || [],
          winnerSeat,
          winnerName: winner?.username || 'Player',
          winnerTeam,
          points,
          trickNumber,
        });
        if (!isLastTrick) {
          setTimeout(() => {
            if (mounted) {
              setCurrentTrick([]);
              setLastTrick(null);
            }
          }, 2000);
        }
      });

      conn.on('RoundOver', ({ scores: s, roundScores: rs, team0Earned, team1Earned, round: r }) => {
        if (!mounted) return;
        setScores(s);
        setRoundOver({ round: r, scores: s, roundScores: rs, team0Earned, team1Earned, countdown: 10 });

        // Countdown from 10 to 0
        let remaining = 10;
        const countdownInterval = setInterval(() => {
          remaining--;
          if (!mounted) { clearInterval(countdownInterval); return; }
          if (remaining <= 0) {
            clearInterval(countdownInterval);
            setRoundOver(null);
            // Host triggers next round
            if (myPlayer && data.players.find(p => p.seat === 0)?.userId === user.userId) {
              conn.invoke('StartNextRound', lobbyId).catch(() => {});
            }
          } else {
            setRoundOver((prev) => prev ? { ...prev, countdown: remaining } : null);
          }
        }, 1000);
      });

      conn.on('GameOver', ({ scores: finalScores, roundScores: rs, team0Earned, team1Earned, winningTeam, team0Players, team1Players }) => {
        if (mounted) {
          setScores(finalScores);
          setGameOver({ scores: finalScores, roundScores: rs, team0Earned, team1Earned, winningTeam, team0Players, team1Players });
        }
      });

      conn.on('ReturnedToLobby', () => {
        if (mounted) {
          navigate(`/lobby/${lobbyId}`);
        }
      });

      conn.on('Error', (msg) => {
        if (!mounted) return;
        setError(msg);
        setPlayLocked(false);
        setTimeout(() => mounted && setError(''), 3000);
      });

      await ensureConnected();
      await conn.invoke('JoinLobby', lobbyId);
      // Request full game state to catch up on anything missed during navigation
      await conn.invoke('GetGameState', lobbyId);
    };

    setup();
    return () => {
      mounted = false;
      clearHandlers(['NewRound', 'HandsDealt', 'ChooseTrumpRequest', 'TrumpChosen', 'CardPlayed', 'NextTurn', 'TrickComplete', 'RoundOver', 'GameOver', 'ReturnedToLobby', 'GameState', 'MyHand', 'Error']);
    };
  }, [lobbyId, user.userId]);

  const playCard = async (card) => {
    if (mySeat !== currentPlayer || waitingForTrump || playLocked) return;
    setPlayLocked(true);
    try {
      await connectionRef.current.invoke('PlayCard', lobbyId, JSON.stringify(card));
    } catch (err) {
      setPlayLocked(false);
      setError(err.message);
    }
  };

  const chooseTrump = async (suitIndex) => {
    try {
      await connectionRef.current.invoke('ChooseTrump', lobbyId, suitIndex);
    } catch (err) {
      setError(err.message);
    }
  };

  const handleReturnToLobby = async () => {
    try {
      await connectionRef.current.invoke('ReturnToLobby', lobbyId);
    } catch (err) {
      setError(err.message);
    }
  };

  const getPlayerPosition = (seat) => {
    const positions = ['bottom', 'left', 'top', 'right'];
    const offset = (seat - mySeat + 4) % 4;
    return positions[offset];
  };

  const SUIT_ORDER = { Hearts: 0, Spades: 1, Diamonds: 2, Clubs: 3 };
  const RANK_ORDER = { '7': 0, '8': 1, '9': 2, 'Jack': 3, 'Queen': 4, 'King': 5, 'Ace': 6, '10': 7 };

  const sortedHand = [...myHand].sort((a, b) => {
    const suitDiff = SUIT_ORDER[a.suit] - SUIT_ORDER[b.suit];
    if (suitDiff !== 0) return suitDiff;
    return RANK_ORDER[a.rank] - RANK_ORDER[b.rank];
  });

  const getTeam = (seat) => seat % 2;
  const isHost = players.find((p) => p.seat === 0)?.userId === user.userId;

  const team0 = players.filter((p) => getTeam(p.seat) === 0);
  const team1 = players.filter((p) => getTeam(p.seat) === 1);
  const myTeam = getTeam(mySeat);

  return (
    <div className="game-page">
      <div className="game-info-bar">
        <span className="round-info">Round {round}</span>
        <span className="team-scores">
          <span className={`team-score ${myTeam === 0 ? 'my-team' : ''}`}>
            Team 1: <strong>{scores[0] || 0}</strong> <span className="round-pts">({roundScores[0] || 0} this round)</span>
          </span>
          <span className="score-divider">|</span>
          <span className={`team-score ${myTeam === 1 ? 'my-team' : ''}`}>
            Team 2: <strong>{scores[1] || 0}</strong> <span className="round-pts">({roundScores[1] || 0} this round)</span>
          </span>
        </span>
        {trump && (
          <span>
            Trump: <strong className={`trump-${trump.toLowerCase()}`}>{SUIT_SYMBOLS[trump]} {trump}</strong>
          </span>
        )}
        {waitingForTrump && <span className="waiting-trump">Waiting for dealer to pick trump...</span>}
        {lastTrick && <span className="trick-result">{lastTrick}</span>}
        {lastTrickData && !showLastTrick && (
          <button className="btn-last-trick" onClick={() => setShowLastTrick(true)}>View Last Trick</button>
        )}
        {error && <span className="error-inline">{error}</span>}
      </div>

      {/* Trump selection overlay for dealer */}
      {waitingForTrump && mySeat === dealerSeat && (
        <div className="trump-overlay">
          <div className="trump-card">
            <h2>Choose Trump Suit</h2>
            <p>You are the dealer. Pick the trump suit for this round.</p>
            <div className="trump-options">
              {SUIT_NAMES.map((suit, i) => (
                <button
                  key={suit}
                  className={`trump-btn trump-btn-${suit.toLowerCase()}`}
                  onClick={() => chooseTrump(i)}
                >
                  <span className="trump-symbol">{SUIT_SYMBOLS[suit]}</span>
                  <span>{suit}</span>
                </button>
              ))}
            </div>
          </div>
        </div>
      )}

      {/* Round over overlay */}
      {roundOver && (
        <div className="round-over-overlay">
          <div className="round-over-card">
            <h2>Round {roundOver.round} Complete</h2>
            <div className="round-scores">
              <div className={`round-score-row ${myTeam === 0 ? 'my-team' : ''}`}>
                <span>Team 1</span>
                <span>
                  {roundOver.roundScores?.[0] || 0} pts
                  {roundOver.team0Earned > 0 ? ` (+${roundOver.team0Earned})` : ' (+0)'}
                </span>
              </div>
              <div className={`round-score-row ${myTeam === 1 ? 'my-team' : ''}`}>
                <span>Team 2</span>
                <span>
                  {roundOver.roundScores?.[1] || 0} pts
                  {roundOver.team1Earned > 0 ? ` (+${roundOver.team1Earned})` : ' (+0)'}
                </span>
              </div>
            </div>
            <div className="round-totals">
              Total: Team 1 <strong>{roundOver.scores[0]}</strong> | Team 2 <strong>{roundOver.scores[1]}</strong>
            </div>
            <p className="next-round-msg">Next round in {roundOver.countdown}s...</p>
          </div>
        </div>
      )}

      <div className="game-table">
        {players.map((p) => {
          const pos = getPlayerPosition(p.seat);
          const trickCard = currentTrick.find((t) => t.seat === p.seat);
          const isCurrentPlayer = p.seat === currentPlayer;
          const team = getTeam(p.seat);
          const isDealer = p.seat === dealerSeat;

          return (
            <div key={p.seat} className={`player-position ${pos}`}>
              <div className={`player-label ${isCurrentPlayer ? 'active' : ''} team-${team}`}>
                {p.username}
                {isDealer && <span className="dealer-badge">D</span>}
                {isCurrentPlayer && <span className="turn-indicator"> (playing)</span>}
                <div className="player-team-info">Team {team + 1}</div>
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
          <img src="/logo-fdk.png" alt="FC De Kampioenen" className="table-logo" />
          {!waitingForTrump && currentTrick.length === 0 && !gameOver && !roundOver && (
            <div className="table-text">
              {currentPlayer === mySeat ? 'Your turn!' : 'Waiting for player...'}
            </div>
          )}
        </div>
      </div>

      <div className="my-hand">
        {sortedHand.map((card) => (
          <PlayingCard
            key={`${card.suit}-${card.rank}`}
            card={card}
            onClick={() => playCard(card)}
            playable={mySeat === currentPlayer && !waitingForTrump && !playLocked}
          />
        ))}
      </div>

      {/* Last Trick overlay */}
      {showLastTrick && lastTrickData && (
        <div className="last-trick-overlay" onClick={() => setShowLastTrick(false)}>
          <div className="last-trick-popup" onClick={(e) => e.stopPropagation()}>
            <h2>Trick {lastTrickData.trickNumber}</h2>
            <div className="last-trick-cards">
              {lastTrickData.cards.map((tc) => {
                const player = players.find((p) => p.seat === tc.seat);
                const isWinner = tc.seat === lastTrickData.winnerSeat;
                return (
                  <div key={tc.seat} className={`last-trick-entry ${isWinner ? 'winner' : ''}`}>
                    <div className="last-trick-player-name">{player?.username || `Seat ${tc.seat}`}</div>
                    <PlayingCard card={tc.card} small />
                    {isWinner && <div className="winner-badge">Winner</div>}
                  </div>
                );
              })}
            </div>
            <div className="last-trick-info">
              <span>{lastTrickData.winnerName} won for Team {lastTrickData.winnerTeam + 1}</span>
              <span className="last-trick-points">+{lastTrickData.points} pts</span>
            </div>
            <button onClick={() => setShowLastTrick(false)}>Close</button>
          </div>
        </div>
      )}

      {/* Game Over overlay */}
      {gameOver && (
        <div className="game-over-overlay">
          <div className="game-over-card">
            <h2>Game Over!</h2>
            <div className="winning-team">
              Team {gameOver.winningTeam + 1} wins!
            </div>
            <div className="team-members">
              {(gameOver.winningTeam === 0 ? gameOver.team0Players : gameOver.team1Players).join(' & ')}
            </div>
            <div className="final-scores">
              <div className={`score-row ${gameOver.winningTeam === 0 ? 'winner' : ''}`}>
                <span>Team 1 ({gameOver.team0Players.join(', ')})</span>
                <span>{gameOver.scores[0]} pts</span>
              </div>
              <div className={`score-row ${gameOver.winningTeam === 1 ? 'winner' : ''}`}>
                <span>Team 2 ({gameOver.team1Players.join(', ')})</span>
                <span>{gameOver.scores[1]} pts</span>
              </div>
            </div>
            {isHost ? (
              <button onClick={handleReturnToLobby}>Back to Lobby</button>
            ) : (
              <p className="waiting-host">Waiting for host to return to lobby...</p>
            )}
          </div>
        </div>
      )}
    </div>
  );
}
