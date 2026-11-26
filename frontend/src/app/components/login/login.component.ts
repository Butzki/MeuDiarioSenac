import { Component } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { Router } from '@angular/router';
import { AutenticacaoService } from '../../services/autenticacao.service';

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './login.component.html',
  styleUrl: './login.component.css'
})
export class LoginComponent {
  nome = '';
  senha = '';
  mensagem = '';

  constructor(private autenticacaoService: AutenticacaoService, private router: Router) { }

  autenticar() {
    this.autenticacaoService.login(this.nome, this.senha).subscribe({
      next: ({ token }) => {
        this.autenticacaoService.salvarToken(token);
        this.router.navigate(['/']);
      },
      error: (erro: HttpErrorResponse) => this.mensagem = this.mensagemDeErro(erro)
    });
  }

  cadastrar() {
    this.autenticacaoService.registrar(this.nome, this.senha).subscribe({
      next: () => this.mensagem = 'Conta criada! Agora clique em Entrar.',
      error: (erro: HttpErrorResponse) => this.mensagem = this.mensagemDeErro(erro)
    });
  }

  private mensagemDeErro(erro: HttpErrorResponse): string {
    if (erro.status === 429) {
      return 'Muitas tentativas. Aguarde alguns segundos.';
    }
    return erro.error?.erro ?? 'Não foi possível conectar ao servidor.';
  }
}
