import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  ViewChild,
  inject,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';

import { AiChatService } from '../../core/services/ai-chat.service';
import { SessionService } from '../../core/services/session.service';

interface ChatMessage {
  id: number;
  role: 'user' | 'assistant' | 'error';
  text: string;
  timestamp: Date;
}

@Component({
  selector: 'sb-ai-chat',
  standalone: true,
  imports: [FormsModule, MatIconModule, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (!session.isAuthenticated()) {
      <section class="signin-card">
        <div class="signin-icon">
          <mat-icon>smart_toy</mat-icon>
        </div>
        <h1>SBMRAS AI Assistant</h1>
        <p>
          Sign in to chat with the AI assistant powered by Microsoft Foundry. You can ask about
          live blood stock, medical resources, facilities, requests, reports, and data quality.
        </p>
        <a class="signin-btn" routerLink="/login" [queryParams]="{ returnUrl: '/chat' }">
          <mat-icon>login</mat-icon>
          <span>Sign in to start chatting</span>
        </a>
      </section>
    } @else {
      <section class="chat-shell">
        <header class="chat-header">
          <div class="chat-title">
            <span class="badge-icon"><mat-icon>smart_toy</mat-icon></span>
            <div>
              <h1>SBMRAS AI Assistant</h1>
              <small>Connected to Microsoft Foundry agent &middot; <code>sbmras-agent</code></small>
            </div>
          </div>
          <button
            type="button"
            class="new-chat-btn"
            (click)="resetChat()"
            [disabled]="sending() || messages().length === 0"
          >
            <mat-icon>refresh</mat-icon>
            <span>New chat</span>
          </button>
        </header>

        <div class="messages" #messagesContainer aria-live="polite">
          @if (messages().length === 0) {
            <div class="empty-state">
              <mat-icon>forum</mat-icon>
              <h2>How can I help you today?</h2>
              <p>Ask anything about blood availability, hospital resources, requests, or analytics.</p>
              <div class="suggestions">
                @for (prompt of suggestions; track prompt) {
                  <button type="button" (click)="sendSuggestion(prompt)">{{ prompt }}</button>
                }
              </div>
            </div>
          } @else {
            @for (msg of messages(); track msg.id) {
              <article class="msg" [class.user]="msg.role === 'user'" [class.assistant]="msg.role === 'assistant'" [class.error]="msg.role === 'error'">
                <span class="msg-avatar">
                  <mat-icon>{{ msg.role === 'user' ? 'person' : msg.role === 'error' ? 'error_outline' : 'smart_toy' }}</mat-icon>
                </span>
                <div class="msg-bubble">
                  <div class="msg-text">{{ msg.text }}</div>
                  <time class="msg-time">{{ formatTime(msg.timestamp) }}</time>
                </div>
              </article>
            }
          }

          @if (sending()) {
            <article class="msg assistant typing">
              <span class="msg-avatar"><mat-icon>smart_toy</mat-icon></span>
              <div class="msg-bubble">
                <span class="dots"><span></span><span></span><span></span></span>
              </div>
            </article>
          }
        </div>

        <form class="composer" (ngSubmit)="send()">
          <textarea
            name="prompt"
            rows="1"
            placeholder="Ask about blood stock, resources, requests, or facilities..."
            [ngModel]="draft()"
            (ngModelChange)="draft.set($event)"
            (keydown)="onKeyDown($event)"
            [disabled]="sending()"
          ></textarea>
          <button type="submit" class="send-btn" [disabled]="sending() || !draft().trim()" aria-label="Send message">
            <mat-icon>send</mat-icon>
          </button>
        </form>
      </section>
    }
  `,
  styles: [`
    :host { display: block; }
    .signin-card {
      max-width: 520px;
      margin: 4rem auto;
      padding: 2.5rem 2rem;
      text-align: center;
      background: #fff;
      border: 1px solid #dce3ea;
      border-radius: 12px;
      box-shadow: 0 10px 28px #0b1f3314;
    }
    .signin-icon {
      display: grid;
      place-items: center;
      width: 64px;
      height: 64px;
      margin: 0 auto 1.25rem;
      border-radius: 50%;
      color: #fff;
      background: linear-gradient(135deg, #0b1f33, #c8102e);
    }
    .signin-icon mat-icon { width: 32px; height: 32px; font-size: 32px; }
    .signin-card h1 { margin: 0 0 .65rem; font-size: 1.5rem; color: #0b1f33; }
    .signin-card p { margin: 0 0 1.75rem; color: #536271; line-height: 1.55; font-size: .95rem; }
    .signin-btn {
      display: inline-flex;
      align-items: center;
      gap: .5rem;
      padding: .75rem 1.4rem;
      border-radius: 8px;
      background: #c8102e;
      color: #fff;
      font-weight: 700;
      text-decoration: none;
    }
    .signin-btn:hover { background: #a80d26; }

    .chat-shell {
      display: flex;
      flex-direction: column;
      height: calc(100vh - 210px);
      min-height: 520px;
      max-width: 980px;
      margin: 0 auto;
      background: #fff;
      border: 1px solid #dce3ea;
      border-radius: 12px;
      overflow: hidden;
      box-shadow: 0 8px 24px #0b1f3312;
    }
    .chat-header {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 1rem;
      padding: .95rem 1.25rem;
      color: #fff;
      background: #0b1f33;
    }
    .chat-title { display: flex; align-items: center; gap: .75rem; }
    .badge-icon {
      display: grid;
      place-items: center;
      width: 2.3rem;
      height: 2.3rem;
      border-radius: 50%;
      background: #c8102e;
      color: #fff;
    }
    .chat-title h1 { margin: 0; font-size: 1.05rem; line-height: 1.2; }
    .chat-title small { color: #b6c5d2; font-size: .75rem; }
    .chat-title code { color: #fff; font-size: .74rem; }
    .new-chat-btn {
      display: inline-flex;
      align-items: center;
      gap: .35rem;
      padding: .45rem .8rem;
      border: 1px solid #ffffff40;
      border-radius: 6px;
      color: #fff;
      background: transparent;
      font: inherit;
      font-size: .82rem;
      cursor: pointer;
    }
    .new-chat-btn:hover:not(:disabled) { background: #ffffff1a; }
    .new-chat-btn:disabled { opacity: .45; cursor: not-allowed; }
    .new-chat-btn mat-icon { width: 18px; height: 18px; font-size: 18px; }

    .messages {
      flex: 1;
      overflow-y: auto;
      padding: 1.25rem;
      display: flex;
      flex-direction: column;
      gap: 1rem;
      background: #f6f8fa;
    }
    .empty-state {
      margin: auto;
      max-width: 560px;
      text-align: center;
      color: #536271;
    }
    .empty-state mat-icon { width: 42px; height: 42px; font-size: 42px; color: #c8102e; opacity: .85; }
    .empty-state h2 { margin: .6rem 0 .35rem; color: #0b1f33; font-size: 1.25rem; }
    .empty-state p { margin: 0 0 1.25rem; font-size: .92rem; }
    .suggestions { display: flex; flex-wrap: wrap; justify-content: center; gap: .5rem; }
    .suggestions button {
      padding: .5rem .85rem;
      border: 1px solid #cbd5df;
      border-radius: 999px;
      background: #fff;
      color: #0b1f33;
      font: inherit;
      font-size: .82rem;
      cursor: pointer;
    }
    .suggestions button:hover { border-color: #c8102e; color: #c8102e; }

    .msg { display: flex; align-items: flex-start; gap: .65rem; max-width: 82%; }
    .msg.user { align-self: flex-end; flex-direction: row-reverse; }
    .msg.assistant, .msg.error { align-self: flex-start; }
    .msg-avatar {
      display: grid;
      place-items: center;
      flex: none;
      width: 2rem;
      height: 2rem;
      border-radius: 50%;
      background: #0b1f33;
      color: #fff;
    }
    .msg.user .msg-avatar { background: #c8102e; }
    .msg.error .msg-avatar { background: #b42318; }
    .msg-avatar mat-icon { width: 18px; height: 18px; font-size: 18px; }
    .msg-bubble {
      padding: .75rem .95rem;
      border-radius: 12px;
      background: #fff;
      border: 1px solid #dce3ea;
      color: #14212e;
      box-shadow: 0 2px 6px #0b1f330a;
    }
    .msg.user .msg-bubble { background: #0b1f33; border-color: #0b1f33; color: #fff; }
    .msg.error .msg-bubble { background: #fef3f2; border-color: #fecdca; color: #b42318; }
    .msg-text { white-space: pre-wrap; word-break: break-word; line-height: 1.5; font-size: .92rem; }
    .msg-time { display: block; margin-top: .35rem; font-size: .68rem; opacity: .65; text-align: right; }

    .dots { display: inline-flex; gap: 5px; align-items: center; height: 20px; }
    .dots span {
      width: 7px;
      height: 7px;
      border-radius: 50%;
      background: #83909c;
      animation: bounce 1.2s infinite ease-in-out both;
    }
    .dots span:nth-child(2) { animation-delay: .15s; }
    .dots span:nth-child(3) { animation-delay: .3s; }
    @keyframes bounce {
      0%, 80%, 100% { transform: scale(0.6); opacity: .5; }
      40% { transform: scale(1); opacity: 1; }
    }

    .composer {
      display: flex;
      align-items: flex-end;
      gap: .65rem;
      padding: .85rem 1rem;
      border-top: 1px solid #dce3ea;
      background: #fff;
    }
    .composer textarea {
      flex: 1;
      resize: none;
      max-height: 140px;
      padding: .65rem .85rem;
      border: 1px solid #cbd5df;
      border-radius: 8px;
      font: inherit;
      font-size: .92rem;
      color: #14212e;
      outline: none;
    }
    .composer textarea:focus { border-color: #0b1f33; }
    .send-btn {
      display: grid;
      place-items: center;
      flex: none;
      width: 42px;
      height: 42px;
      border: 0;
      border-radius: 8px;
      background: #c8102e;
      color: #fff;
      cursor: pointer;
    }
    .send-btn:hover:not(:disabled) { background: #a80d26; }
    .send-btn:disabled { opacity: .45; cursor: not-allowed; }
  `],
})
export class AiChat {
  readonly session = inject(SessionService);
  private readonly aiChat = inject(AiChatService);

  @ViewChild('messagesContainer') private messagesContainer?: ElementRef<HTMLDivElement>;

  readonly messages = signal<ChatMessage[]>([]);
  readonly draft = signal('');
  readonly sending = signal(false);
  private previousResponseId: string | null = null;
  private nextId = 1;

  readonly suggestions = [
    'Show overall SBMRAS stats',
    'Check O+ blood availability',
    'List open blood requests',
    'Show data quality issues',
  ];

  onKeyDown(event: KeyboardEvent): void {
    if (event.key === 'Enter' && !event.shiftKey) {
      event.preventDefault();
      void this.send();
    }
  }

  sendSuggestion(text: string): void {
    this.draft.set(text);
    void this.send();
  }

  resetChat(): void {
    this.messages.set([]);
    this.previousResponseId = null;
    this.draft.set('');
  }

  async send(): Promise<void> {
    const text = this.draft().trim();
    if (!text || this.sending()) return;

    this.draft.set('');
    this.appendMessage('user', text);
    this.sending.set(true);

    try {
      const response = await this.aiChat.sendMessage(text, this.previousResponseId);
      this.previousResponseId = response.responseId;
      this.appendMessage('assistant', response.reply || 'No response received.');
    } catch (error: unknown) {
      const msg =
        error && typeof error === 'object' && 'message' in error
          ? String((error as { message: unknown }).message)
          : 'Could not reach the AI assistant. Please try again.';
      this.appendMessage('error', msg);
    } finally {
      this.sending.set(false);
    }
  }

  formatTime(date: Date): string {
    return date.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' });
  }

  private appendMessage(role: ChatMessage['role'], text: string): void {
    this.messages.update((items) => [
      ...items,
      { id: this.nextId++, role, text, timestamp: new Date() },
    ]);
    queueMicrotask(() => {
      const el = this.messagesContainer?.nativeElement;
      if (el) el.scrollTop = el.scrollHeight;
    });
  }
}
