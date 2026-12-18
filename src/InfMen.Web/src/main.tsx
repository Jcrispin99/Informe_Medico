import '@fontsource-variable/red-hat-display';
import '@fontsource-variable/red-hat-text';
import './lampara.css';
import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { App } from './App';

createRoot(document.getElementById('raiz')!).render(<StrictMode><App /></StrictMode>);
