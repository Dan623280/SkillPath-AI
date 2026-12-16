import { Component } from '@angular/core';
import { SupportPage } from './support/support-page';

@Component({
  selector: 'app-root',
  imports: [SupportPage],
  template: '<app-support-page />',
})
export class App {}
