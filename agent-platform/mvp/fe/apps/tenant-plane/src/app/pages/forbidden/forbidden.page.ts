import { Component, inject } from '@angular/core';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzResultModule } from 'ng-zorro-antd/result';
import { AuthService } from '@fe/core-auth';

@Component({
  selector: 'tapp-forbidden-page',
  standalone: true,
  imports: [NzButtonModule, NzResultModule],
  templateUrl: './forbidden.page.html',
  styleUrl: './forbidden.page.scss',
})
export class ForbiddenPage {
  private readonly auth = inject(AuthService);

  switchAccount(): void {
    this.auth.logoutAndReturn('/login');
  }
}