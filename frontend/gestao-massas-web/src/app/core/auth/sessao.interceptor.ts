import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';

import { AuthService } from './auth.service';

/** Leva ao login quando a sessão termina durante o uso. */
export const sessaoInterceptor: HttpInterceptorFn = (requisicao, proximo) => {
  const auth = inject(AuthService);
  const router = inject(Router);

  return proximo(requisicao).pipe(
    catchError((erro: unknown) => {
      if (erro instanceof HttpErrorResponse && erro.status === 401 && auth.autenticado()) {
        auth.limparSessao();
        void router.navigate(['/login'], { queryParams: { voltarPara: router.url } });
      }

      return throwError(() => erro);
    }),
  );
};
