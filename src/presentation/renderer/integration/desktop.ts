import { connectWebView } from './webview';

const webview = window.chrome?.webview;

// The Web preview has no window to talk to and only shows the interface.
export const desktop = webview && connectWebView(webview);
