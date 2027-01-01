# Rusty Safe

Add-on do rustyfiles que cria uma unidade protegida por senha. A proteção é o BitLocker do Windows (XTS-AES 256) dentro de um disco virtual `.vhdx`. O programa não tem criptografia própria e não usa a internet.

O programa já se chamou Cofre; a primeira abertura do Rusty Safe aproveita a lista e os ajustes antigos.

Precisa do Windows 11 Pro para criar cofres. Idiomas: português, inglês, espanhol, alemão e japonês.

## Instalar e remover

Abra `saida\RustySafe-Setup.exe`, escolha idioma, estilo (Mac ou Windows) e tema, e aceite a permissão do Windows. Rodar de novo atualiza: o cofre aberto é trancado antes, e a lista de cofres fica. Para remover, use **Aplicativos instalados** nas Configurações do Windows.

- O programa fica em `C:\Arquivos de Programas\Rusty Safe`, onde só um administrador pode trocá-lo. Isso importa porque o Rusty Safe pede permissão de administrador ao abrir.
- O instalador não baixa nada, não cria serviço nem tarefa, e a parte com permissão não aceita caminhos de fora.
- **Não tem assinatura digital.** O Windows mostra "Editor desconhecido" e, em outro PC, o SmartScreen pode avisar. Confira o arquivo com `saida\SHA256.txt`. Para tirar o aviso é preciso um certificado de assinatura de código.

## Usar

1. Abra o Rusty Safe pelo menu Iniciar, clique em **Criar cofre** e aceite a permissão do Windows.
2. Guarde a chave de recuperação **fora** do cofre. Sem a senha e sem a chave, os arquivos se perdem para sempre.
3. Use a unidade como uma pasta comum e clique em **Trancar agora** ao terminar.

O cofre tranca sozinho sem uso do PC (15 minutos, ajustável), ao bloquear a tela e ao suspender. Com arquivos abertos, ele espera e avisa.

## Configurações

Pela engrenagem: idioma, estilo, tema (igual ao do rustyfiles ou do PC, claro ou escuro), transparência, tempo e motivos para trancar, o que fazer ao fechar, mostrar a pasta ao abrir e onde guardar cofres novos. O tamanho do cofre aceita qualquer valor em MB ou GB, a partir de 128 MB.

## Cuidados

- Mantenha cópia do arquivo `.vhdx` em outro disco, feita com o cofre **trancado**. Se o arquivo se corromper, nem a senha resolve.
- Não deixe o disco do PC encher com o cofre aberto.
- Enquanto está aberto, qualquer programa seu lê os arquivos. O cofre protege quando está trancado.
- Abrir arquivos pode deixar rastros fora dele, como miniaturas, listas de recentes e temporários.

## Onde ficam as coisas

- Cofres: `C:\Users\<você>\Vaults`, ou `Cofres` para quem já tinha essa pasta. Dá para mudar nas configurações. Remover o add-on não os apaga.
- Lista de cofres e ajustes: `%APPDATA%\rustysafe\config.txt`. Nunca guarda senha nem chave.
- Sem este programa: dê dois cliques no `.vhdx` e o próprio Windows pede a senha.

## Compilar e testar

`compilar.ps1` usa o compilador que já vem no Windows. `teste.exe <pasta vazia>`, como administrador, confere o motor com arquivos de exemplo e grava `resultado.txt`. Os textos ficam em `Idioma.cs`.
