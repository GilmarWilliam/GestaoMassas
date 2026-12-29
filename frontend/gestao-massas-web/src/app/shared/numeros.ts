import { formatNumber } from '@angular/common';
import { Pipe, PipeTransform } from '@angular/core';
import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';

const MILHARES = /^\d{1,3}(\.\d{3})+$/;

/** Lê um número inteiro digitado, como "500" ou "1.000". Devolve null se não for válido. */
export function lerInteiro(texto: string): number | null {
  const limpo = texto.trim();
  return /^\d+$/.test(limpo) || MILHARES.test(limpo) ? Number(limpo.replaceAll('.', '')) : null;
}

/** Lê um valor em reais, como "12,50", "12.50", "1.234,56" ou "R$ 12". Devolve null se não for válido. */
export function lerValor(texto: string): number | null {
  const limpo = texto.replace('R$', '').trim();

  // Um ponto seguido de três dígitos separa milhares; seguido de um ou dois, separa centavos.
  if (/^\d+\.\d{1,2}$/.test(limpo)) {
    return Number(limpo);
  }

  const [reais, centavos, ...resto] = limpo.split(',');
  const inteiro = lerInteiro(reais);

  if (inteiro === null || resto.length || (centavos !== undefined && !/^\d{1,2}$/.test(centavos))) {
    return null;
  }

  return Number(`${inteiro}.${centavos ?? 0}`);
}

/** Exige que o texto seja um número aceito por `ler`, entre os limites. */
export function numeroEntre(
  ler: (texto: string) => number | null,
  minimo: number,
  maximo: number,
): ValidatorFn {
  return (campo: AbstractControl<string>): ValidationErrors | null => {
    const valor = ler(campo.value);
    return valor === null || valor < minimo || valor > maximo ? { numero: true } : null;
  };
}

/** Mostra gramas como "500 g" ou "1,5 kg". */
@Pipe({ name: 'peso' })
export class PesoPipe implements PipeTransform {
  transform(gramas: number): string {
    return gramas < 1000 ? `${gramas} g` : `${formatNumber(gramas / 1000, 'pt-BR', '1.0-3')} kg`;
  }
}
