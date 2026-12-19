import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

import { ApiService } from './api.service';

export interface AiChatResponse {
  reply: string;
  responseId: string | null;
  agentName: string;
}

@Injectable({ providedIn: 'root' })
export class AiChatService {
  private readonly api = inject(ApiService);

  sendMessage(message: string, previousResponseId?: string | null): Promise<AiChatResponse> {
    return firstValueFrom(
      this.api.post<AiChatResponse>('ai/chat', {
        message,
        previousResponseId: previousResponseId ?? null,
      }),
    );
  }
}
