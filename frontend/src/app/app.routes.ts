import { Routes } from '@angular/router';
import { LoginComponent } from './components/login/login.component';
import { RegistrosComponent } from './components/registros/registros.component';
import { autenticacaoGuard } from './services/autenticacao.guard';

export const routes: Routes = [
  { path: 'login', component: LoginComponent },
  { path: '', component: RegistrosComponent, canActivate: [autenticacaoGuard] },
  { path: '**', redirectTo: '' }
];
