import { Component, OnInit } from '@angular/core';
import { CardRegistroComponent } from './card-registro/card-registro.component';
import { Registro } from './card-registro/Registro';
import { NgFor } from '@angular/common';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { retry, throwError, timer } from 'rxjs';
import { AutenticacaoService } from '../../services/autenticacao.service';

@Component({
  selector: 'app-registros',
  standalone: true,
  imports: [CardRegistroComponent, NgFor, FormsModule],
  templateUrl: './registros.component.html',
  styleUrl: './registros.component.css'
})
export class RegistrosComponent implements OnInit {

  private readonly apiUrl = '/api/registros';

  registrosOrigem: Registro[] = [];
  modalSolicitado: boolean = false;

  novoRegistro: Registro = this.criarRegistroVazio();

  constructor(private _http: HttpClient, private autenticacaoService: AutenticacaoService, private router: Router) {}

  ngOnInit(): void {
    this._http.get<Registro[]>(this.apiUrl, { transferCache: false }).pipe(
      retry({
        count: 3,
        delay: (erro: HttpErrorResponse, tentativa: number) =>
          erro.status === 0 || erro.status >= 500
            ? timer(500 * 2 ** tentativa)
            : throwError(() => erro)
      })
    ).subscribe({
      next: (registros) => {
        this.registrosOrigem = registros;
      },
      error: (error) => {
        console.error('Erro ao buscar registros:', error);
      }
    });
  }

  adicionarRegistro(): void {
    const corpo = {
      titulo: this.novoRegistro.titulo,
      conteudo: this.novoRegistro.conteudo
    };

    this._http.post<Registro>(this.apiUrl, corpo).subscribe({
      next: (registro) => {
        this.registrosOrigem.push(registro);
        this.novoRegistro = this.criarRegistroVazio();
        this.modalSolicitado = false;
      },
      error: (error) => {
        console.error('Erro ao salvar registro:', error);
      }
    });
  }

  sair(): void {
    this.autenticacaoService.sair();
    this.router.navigate(['/login']);
  }

  private criarRegistroVazio(): Registro {
    return {
      titulo: '',
      data: new Date(),
      conteudo: ''
    };
  }
}
