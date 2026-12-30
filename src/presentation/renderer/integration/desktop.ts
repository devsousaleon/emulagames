import type { DesktopApi } from '../../../shared/desktop-api';
import { connectWebView } from './webview';

declare global {
  interface Window { arcade?: DesktopApi }
}

const webview = window.chrome?.webview;

// Electron provides the calls ready to use, and WebView2 only a channel of messages.
export const desktop = window.arcade ?? (webview && connectWebView(webview));
