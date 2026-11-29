import { createRoot } from 'react-dom/client';
import { App } from './app/App';
import './styles/index.css';

const element = document.getElementById('root');
if (element) createRoot(element).render(<App />);
