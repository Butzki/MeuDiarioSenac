import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AutenticacaoService } from './autenticacao.service';

export const autenticacaoGuard: CanActivateFn = () => {
  const token = inject(AutenticacaoService).obterToken();
  return token ? true : inject(Router).createUrlTree(['/login']);
};
