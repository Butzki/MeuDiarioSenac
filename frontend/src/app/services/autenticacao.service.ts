import { HttpClient } from "@angular/common/http";
import { Injectable } from "@angular/core";
import { Observable } from "rxjs";

@Injectable ({
    providedIn: 'root'
})

export class AutenticacaoService {
    private readonly apiUrl = '/api/usuarios';

    constructor(private http: HttpClient) { }

    login(nome: string, senha: string): Observable<{ token: string }> {
        return this.http.post<{ token: string }>(`${this.apiUrl}/login`, { nome, senha });
    }

    registrar(nome: string, senha: string): Observable<string> {
        return this.http.post<string>(`${this.apiUrl}/registrar`, { nome, senha });
    }

    salvarToken(token: string): void {
        localStorage.setItem('token', token);
    }

    obterToken(): string | null {
        return typeof localStorage === 'undefined' ? null : localStorage.getItem('token');
    }

    sair(): void {
        localStorage.removeItem('token');
    }
}
