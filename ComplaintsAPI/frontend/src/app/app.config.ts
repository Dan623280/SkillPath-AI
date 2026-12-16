import { registerLocaleData } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import localeEsCo from '@angular/common/locales/es-CO';
import { ApplicationConfig, LOCALE_ID } from '@angular/core';

registerLocaleData(localeEsCo);

export const appConfig: ApplicationConfig = {
  providers: [provideHttpClient(), { provide: LOCALE_ID, useValue: 'es-CO' }],
};
