import {
  Component,
  OnDestroy,
  HostListener,
  ElementRef,
  ViewChild,
  inject,
  computed,
  effect,
  signal
} from '@angular/core';

import {
  Router,
  RouterOutlet,
  RouterLink,
  RouterLinkActive
} from '@angular/router';

import { Auth } from '../../services/auth';

import {
  NotificationService
} from '../../services/notification';

@Component({
  selector: 'app-app-layout',
  standalone: true,
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive
  ],
  templateUrl: './app-layout.html',
  styleUrl: './app-layout.css'
})
export class AppLayout implements OnDestroy {

  private readonly auth = inject(Auth);

  private readonly router = inject(Router);

  private readonly notificationService =
    inject(NotificationService);

  @ViewChild('accountMenu')
  private accountMenu?: ElementRef<HTMLElement>;

  @ViewChild('accountTrigger')
  private accountTrigger?: ElementRef<HTMLButtonElement>;

  readonly currentUser =
    this.auth.currentUser;

  readonly profileOpen =
    signal(false);
  readonly connectionStatus =
    this.notificationService.connectionStatus;
  readonly unreadCount =
    this.notificationService.unreadCount;
  readonly unreadBadgeLabel = computed(() => {
    const count = this.unreadCount();
    return count > 99
      ? '99+'
      : count.toString();
  });
  readonly liveStatusLabel = computed(() => {
    switch (this.connectionStatus()) {
      case 'Connected':
        return 'Live Connected';
      case 'Connecting':
        return 'Connecting';
      case 'Reconnecting':
        return 'Reconnecting';
      default:
        return 'Disconnected';
    }
  });

  readonly userInitials = computed(() => {

    const fullName =
      this.currentUser()?.fullName?.trim();

    if (!fullName) {
      return 'U';
    }

    return fullName
      .split(/\s+/)
      .filter(Boolean)
      .slice(0, 2)
      .map(part =>
        part.charAt(0).toUpperCase()
      )
      .join('');

  });

  private readonly sessionEffect = effect(() => {

    if (this.auth.isAuthenticated()) {

      this.notificationService.startConnection();

    } else {

      this.profileOpen.set(false);

      void this.notificationService.stopConnection();

      // Wait for the server-side logout
      // operation before redirecting.

      if (!this.auth.loggingOut()) {

        void this.router.navigate(
          ['/login'],
          {
            replaceUrl: true
          }
        );

      }

    }

  });

  toggleProfile(): void {

    this.profileOpen.update(
      value => !value
    );

  }

  @HostListener('document:click', ['$event'])
  onDocumentClick(
    event: MouseEvent
  ): void {

    if (!this.profileOpen()) {
      return;
    }

    const target = event.target;

    if (
      target instanceof Node &&
      !this.accountMenu?.nativeElement.contains(target)
    ) {

      this.profileOpen.set(false);

    }

  }

  @HostListener('document:keydown.escape')
  onEscape(): void {

    if (this.profileOpen()) {

      this.profileOpen.set(false);

      this.accountTrigger?.nativeElement.focus();

    }

  }

  async logout(): Promise<void> {

    this.profileOpen.set(false);

    await this.auth.logout();

    await this.router.navigate(
      ['/login'],
      {
        replaceUrl: true
      }
    );

  }

  ngOnDestroy(): void {

    this.sessionEffect.destroy();

    void this.notificationService.stopConnection();

  }

}