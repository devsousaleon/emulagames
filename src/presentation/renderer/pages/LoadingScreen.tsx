import type { StartupProgress } from '../../../shared/desktop-api';

export function LoadingScreen({ progress }: { progress: StartupProgress }) {
  return <main className="startup">
    <img src="./controller.png" alt="" />
    <h1>Estação Play</h1>
    <p role="status">{progress.label}</p>
    <progress aria-label="Carregamento da Estação Play" value={progress.percent} max={100} />
    <small>{progress.percent}%</small>
  </main>;
}
