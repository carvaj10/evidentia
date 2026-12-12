import * as signalR from '@microsoft/signalr';
import type { AgentTask, Folio } from '../types/api';
import { getCsrfToken, resolveApiUrl } from './client';

export interface BackendCaseEvent {
  type?: string;
  event_type?: string;
  event?: string;
  case_id?: string;
  payload?: Record<string, unknown>;
}

export interface CaseRealtimeHandlers {
  onEvidenceUpdated?: (folio: Folio) => void;
  onEvidencesChanged?: () => void;
  onAgentUpdated?: (task: AgentTask) => void;
  onAnalysisUpdated?: () => void;
  onAnalysisStale?: (reason: string | null) => void;
  onErrorCode?: (errorCode: string) => void;
  onReconnected?: () => void;
  onConnectionStateChange?: (state: 'connected' | 'reconnecting' | 'disconnected') => void;
}

export class CaseRealtimeClient {
  private connection: signalR.HubConnection | null = null;
  private activeCaseId: string | null = null;
  private connectVersion = 0;

  async connect(caseId: string, handlers: CaseRealtimeHandlers): Promise<void> {
    const version = ++this.connectVersion;
    await this.stopActiveConnection();
    if (version !== this.connectVersion) return;

    this.activeCaseId = caseId;
    const csrf = getCsrfToken();
    const hubHeaders: Record<string, string> = {
      'X-Evidentia-Client': 'web',
      ...(csrf ? { 'X-CSRF-TOKEN': csrf } : {}),
    };

    const connection = new signalR.HubConnectionBuilder()
      .withUrl(resolveApiUrl('/hubs/cases'), {
        withCredentials: true,
        headers: hubHeaders,
      })
      .withAutomaticReconnect([1000, 3000, 5000, 10000])
      .configureLogging(signalR.LogLevel.None)
      .build();

    // Primary real-time channel from the Evidentia .NET backend:
    // Events are notifications; on receipt, re-fetch the corresponding REST resource(s).
    connection.on('ReceiveCaseEvent', (rawEvent: BackendCaseEvent | string | null) => {
      if (version !== this.connectVersion || !rawEvent) return;
      const eventType =
        typeof rawEvent === 'string'
          ? rawEvent
          : (rawEvent.type ?? rawEvent.event_type ?? rawEvent.event ?? '');
      const errorCode =
        typeof rawEvent === 'object' &&
        rawEvent?.payload &&
        typeof rawEvent.payload.error_code === 'string'
          ? rawEvent.payload.error_code
          : null;

      if (errorCode) {
        handlers.onErrorCode?.(errorCode);
      }

      if (eventType === 'evidence.analyzed') {
        // evidence.analyzed signals a finished document-level analysis -> refresh analyses
        handlers.onAnalysisUpdated?.();
      } else if (eventType === 'evidence.processed' || eventType === 'evidence.deleted') {
        // Both mark case analyses stale -> refresh evidences AND analyses
        handlers.onEvidencesChanged?.();
        handlers.onAnalysisUpdated?.();
      } else if (eventType === 'evidence.failed') {
        handlers.onEvidencesChanged?.();
      } else if (
        eventType === 'agent.progress' ||
        eventType === 'analysis.completed' ||
        eventType === 'analysis.failed'
      ) {
        handlers.onAnalysisUpdated?.();
      } else if (eventType.startsWith('evidence.')) {
        handlers.onEvidencesChanged?.();
      } else if (eventType.startsWith('analysis.') || eventType.startsWith('agent.')) {
        handlers.onAnalysisUpdated?.();
      }
    });

    // Backwards-compatible event listeners
    connection.on('EvidenceUpdated', (folio: Folio) => {
      if (version === this.connectVersion) handlers.onEvidenceUpdated?.(folio);
    });

    connection.on('AgentStatusUpdated', (task: AgentTask) => {
      if (version === this.connectVersion) handlers.onAgentUpdated?.(task);
    });

    connection.on('AnalysisUpdated', () => {
      if (version === this.connectVersion) handlers.onAnalysisUpdated?.();
    });

    connection.on('AnalysisStale', (payload: { reason?: string | null } | string | null) => {
      if (version !== this.connectVersion) return;
      const reason = typeof payload === 'string' ? payload : (payload?.reason ?? null);
      handlers.onAnalysisStale?.(reason);
    });

    connection.onreconnecting(() => {
      if (version === this.connectVersion) handlers.onConnectionStateChange?.('reconnecting');
    });

    connection.onreconnected(async () => {
      if (version !== this.connectVersion) return;
      handlers.onConnectionStateChange?.('connected');
      if (this.activeCaseId) {
        try {
          await connection.invoke('JoinCase', this.activeCaseId);
        } catch {
          // Ignore join retry failures
        }
      }
      handlers.onReconnected?.();
    });

    connection.onclose(() => {
      if (version === this.connectVersion) handlers.onConnectionStateChange?.('disconnected');
    });

    this.connection = connection;

    try {
      await connection.start();
      if (version !== this.connectVersion) {
        await connection.stop().catch(() => undefined);
        return;
      }
      await connection.invoke('JoinCase', caseId);
      if (version === this.connectVersion) {
        handlers.onConnectionStateChange?.('connected');
      }
    } catch {
      if (version === this.connectVersion) {
        handlers.onConnectionStateChange?.('disconnected');
      }
    }
  }

  async disconnect(): Promise<void> {
    this.connectVersion += 1;
    await this.stopActiveConnection();
  }

  private async stopActiveConnection(): Promise<void> {
    const conn = this.connection;
    const caseId = this.activeCaseId;
    this.connection = null;
    this.activeCaseId = null;

    if (!conn) return;
    try {
      if (caseId && conn.state === signalR.HubConnectionState.Connected) {
        await conn.invoke('LeaveCase', caseId);
      }
      await conn.stop();
    } catch {
      // Ignore cleanup errors
    }
  }
}
