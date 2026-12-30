export interface UpdateStatus {
  phase: 'unsupported' | 'idle' | 'checking' | 'current' | 'downloading' | 'ready' | 'failed';
  version?: string;
  percent?: number;
  detail?: string;
}
