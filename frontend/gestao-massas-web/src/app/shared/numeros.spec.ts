import { registerLocaleData } from '@angular/common';
import localePt from '@angular/common/locales/pt';

import { PesoPipe, lerInteiro, lerValor } from './numeros';

registerLocaleData(localePt, 'pt-BR');

describe('números', () => {
  it.each([
    ['12,50', 12.5],
    ['12,5', 12.5],
    ['12.50', 12.5],
    ['12', 12],
    ['0,05', 0.05],
    ['1.234', 1234],
    ['1.234,56', 1234.56],
    ['R$ 7,90', 7.9],
  ])('lê o valor "%s"', (texto, esperado) => expect(lerValor(texto)).toBe(esperado));

  it.each(['', 'abc', '-5', '12,505', '1,2,3', ',50', '12,', '1.23,45', '1e3'])(
    'recusa o valor "%s"',
    (texto) => expect(lerValor(texto)).toBeNull(),
  );

  it('lê inteiros e recusa decimais, para não confundir kg com gramas', () => {
    expect(lerInteiro('500')).toBe(500);
    expect(lerInteiro('1.000')).toBe(1000);
    expect(lerInteiro('0,5')).toBeNull();
    expect(lerInteiro('1.5')).toBeNull();
    expect(lerInteiro('')).toBeNull();
  });

  it('mostra o peso em gramas ou quilos', () => {
    const peso = new PesoPipe();
    expect(peso.transform(500)).toBe('500 g');
    expect(peso.transform(1000)).toBe('1 kg');
    expect(peso.transform(1500)).toBe('1,5 kg');
  });
});
