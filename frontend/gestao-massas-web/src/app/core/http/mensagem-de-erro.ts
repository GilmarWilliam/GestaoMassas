import { HttpErrorResponse } from '@angular/common/http';

/** Extrai a mensagem enviada pela API, ou devolve um texto adequado à falha. */
export function mensagemDeErro(erro: unknown): string {
  if (erro instanceof HttpErrorResponse) {
    if (erro.status === 0) {
      return 'Sem conexão com o sistema. Verifique a internet e tente novamente.';
    }

    // Erros de validação vêm agrupados por campo.
    if (erro.status === 400 && erro.error?.errors) {
      return Object.values(erro.error.errors as Record<string, string[]>)
        .flat()
        .join(' ');
    }

    if (typeof erro.error?.detail === 'string') {
      return erro.error.detail;
    }
  }

  return 'Ocorreu um erro inesperado. Tente novamente em instantes.';
}
