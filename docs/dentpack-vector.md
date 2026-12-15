# Vecteur de test du format .dentpack

Colis de bon de travail signe, genere de facon deterministe par
tests/Tests.cs (T42). Ce fichier est regenere par :

    tests-check.exe --gen-vector

et la suite de tests verifie que le colis regenere est identique
octet par octet a la valeur ci-dessous avant de l'importer.

## Empreinte de l'emetteur (SHA-256, hex minuscule)

9cceafea0d16278e37910e52a3372bedcd687c76616309e0a3b252b979c11613

Lecture a voix haute : 9cce afea 0d16 278e 3791 0e52 a337 2bed cd68 7c76 6163 09e0 a3b2 52b9 79c1 1613

## Cle publique de test (RSAKeyValue XML)

```xml
<RSAKeyValue><Modulus>pJgAod0iTUg3jsybZ6aJPUtS55rEGCCeham3mU4fzFAmyLDVyb4GziKZsmWOg1KEpVAmOmJrHbvXt26QHI0QOLtXXj2nKuMQupN8/5ElYXLeu2WaMd/rSmXe/Bd0akUQDFvqVlhmk9pOtwYpUpoUPSxM6/3Ib/HtGaUgJMj8yfIYVFCTPz1TQExhc5ZsJRaiyekrx3rPj7o3dlZBmUegMOx+myxIbIWfOUiHvzWVMb5tlVBh7K2uqyS8SaMVSWBpvZ246U2/p803DuJN87sCjIpdQZ7GjqeBq7IMfuV4G6uqG/MHhH4i4dMB7FHbb2xm3OmC8hXudEIqEU6kx1dNcQ==</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>
```

## Manifeste signe (manifest.json)

```json
{"format":"dentpack","formatVersion":1,"packageId":"11111111-2222-3333-4444-555555555555","kind":"workorder","createdUtc":"2026-01-15T10:30:00Z","expiresUtc":"2027-01-15T00:00:00Z","sender":{"name":"Cabinet Vecteur","role":"cabinet","siret":"99999999999999","fingerprint":"9cceafea0d16278e37910e52a3372bedcd687c76616309e0a3b252b979c11613"},"recipient":{"name":"Labo Test SARL","role":"labo","siret":"","fingerprint":""},"ref":{"workNumber":"","externalRef":"11111111-2222-3333-4444-555555555555"},"data":{"practice":{"name":"Cabinet Vecteur","siret":"99999999999999","address":"4 avenue des Cabinets","postalCode":"75001","city":"Paris"},"patient":{"code":"P-00420","name":"Patiente Vecteur","initials":"PJ"},"lines":[{"description":"zir","teeth":"36","shade":"A2","material":"","quantity":1,"notes":""}],"dueDate":"2026-01-22","fittingDate":"","instructions":"Vecteur de test du format dentpack.","urgent":false},"files":[{"path":"ordonnance.txt","name":"ordonnance.txt","type":"autre","size":54,"sha256":"abae9ae3ea0a9558107b275e07800287ef3a642bba97b22c93d34d33899510fd"}]}
```

## Colis complet (base64, ZIP stocke)

-----BEGIN DENTPACK BASE64-----
UEsDBBQAAAAAAMBTL1zLwVNgMwQAADMEAAANAAAAbWFuaWZlc3QuanNvbnsiZm9ybWF0IjoiZGVu
dHBhY2siLCJmb3JtYXRWZXJzaW9uIjoxLCJwYWNrYWdlSWQiOiIxMTExMTExMS0yMjIyLTMzMzMt
NDQ0NC01NTU1NTU1NTU1NTUiLCJraW5kIjoid29ya29yZGVyIiwiY3JlYXRlZFV0YyI6IjIwMjYt
MDEtMTVUMTA6MzA6MDBaIiwiZXhwaXJlc1V0YyI6IjIwMjctMDEtMTVUMDA6MDA6MDBaIiwic2Vu
ZGVyIjp7Im5hbWUiOiJDYWJpbmV0IFZlY3RldXIiLCJyb2xlIjoiY2FiaW5ldCIsInNpcmV0Ijoi
OTk5OTk5OTk5OTk5OTkiLCJmaW5nZXJwcmludCI6IjljY2VhZmVhMGQxNjI3OGUzNzkxMGU1MmEz
MzcyYmVkY2Q2ODdjNzY2MTYzMDllMGEzYjI1MmI5NzljMTE2MTMifSwicmVjaXBpZW50Ijp7Im5h
bWUiOiJMYWJvIFRlc3QgU0FSTCIsInJvbGUiOiJsYWJvIiwic2lyZXQiOiIiLCJmaW5nZXJwcmlu
dCI6IiJ9LCJyZWYiOnsid29ya051bWJlciI6IiIsImV4dGVybmFsUmVmIjoiMTExMTExMTEtMjIy
Mi0zMzMzLTQ0NDQtNTU1NTU1NTU1NTU1In0sImRhdGEiOnsicHJhY3RpY2UiOnsibmFtZSI6IkNh
YmluZXQgVmVjdGV1ciIsInNpcmV0IjoiOTk5OTk5OTk5OTk5OTkiLCJhZGRyZXNzIjoiNCBhdmVu
dWUgZGVzIENhYmluZXRzIiwicG9zdGFsQ29kZSI6Ijc1MDAxIiwiY2l0eSI6IlBhcmlzIn0sInBh
dGllbnQiOnsiY29kZSI6IlAtMDA0MjAiLCJuYW1lIjoiUGF0aWVudGUgVmVjdGV1ciIsImluaXRp
YWxzIjoiUEoifSwibGluZXMiOlt7ImRlc2NyaXB0aW9uIjoiemlyIiwidGVldGgiOiIzNiIsInNo
YWRlIjoiQTIiLCJtYXRlcmlhbCI6IiIsInF1YW50aXR5IjoxLCJub3RlcyI6IiJ9XSwiZHVlRGF0
ZSI6IjIwMjYtMDEtMjIiLCJmaXR0aW5nRGF0ZSI6IiIsImluc3RydWN0aW9ucyI6IlZlY3RldXIg
ZGUgdGVzdCBkdSBmb3JtYXQgZGVudHBhY2suIiwidXJnZW50IjpmYWxzZX0sImZpbGVzIjpbeyJw
YXRoIjoib3Jkb25uYW5jZS50eHQiLCJuYW1lIjoib3Jkb25uYW5jZS50eHQiLCJ0eXBlIjoiYXV0
cmUiLCJzaXplIjo1NCwic2hhMjU2IjoiYWJhZTlhZTNlYTBhOTU1ODEwN2IyNzVlMDc4MDAyODdl
ZjNhNjQyYmJhOTdiMjJjOTNkMzRkMzM4OTk1MTBmZCJ9XX1QSwMEFAAAAAAAwFMvXKBpl2EAAQAA
AAEAAA0AAABzaWduYXR1cmUuc2lnJ6Uc3j+Hn4lXTGHm8b++G479Wx+koasB3/XdBfYkr8ZF3kVo
PWnzRHjUdflhn1M8OVBPvPmmNK+SF8c+SVx69OIYU6jCdoT4doGmd5H3fsWefz3ZktshbEaImBx5
Gq/9nuDT7+taReLs11AKkRMKWRpx06t9yulOFqmfsaZm8dH08QvCfPnLHxpvaIS50WzJZYSm5Lb4
zqn2qDcbLSM0y3ggrFBD61aiFGTtaQ+L9sCj43+40xZv0KSHSC0x8JJkahSSr/QlmXCxHPrzKTTF
aYJxEdXzDf1d8ISYL04MopJTvmA+NkREBmGTLPcptQ0v7vIzKmmqWSTD3LfNsiqQXVBLAwQUAAAA
AADAUy9cTHZhqp8BAACfAQAADgAAAHNlbmRlci5kZW50a2V5PFJTQUtleVZhbHVlPjxNb2R1bHVz
PnBKZ0FvZDBpVFVnM2pzeWJaNmFKUFV0UzU1ckVHQ0NlaGFtM21VNGZ6RkFteUxEVnliNEd6aUta
c21XT2cxS0VwVkFtT21Kckhidlh0MjZRSEkwUU9MdFhYajJuS3VNUXVwTjgvNUVsWVhMZXUyV2FN
ZC9yU21YZS9CZDBha1VRREZ2cVZsaG1rOXBPdHdZcFVwb1VQU3hNNi8zSWIvSHRHYVVnSk1qOHlm
SVlWRkNUUHoxVFFFeGhjNVpzSlJhaXlla3J4M3JQajdvM2RsWkJtVWVnTU94K215eEliSVdmT1Vp
SHZ6V1ZNYjV0bFZCaDdLMnVxeVM4U2FNVlNXQnB2WjI0NlUyL3A4MDNEdUpOODdzQ2pJcGRRWjdH
anFlQnE3SU1mdVY0RzZ1cUcvTUhoSDRpNGRNQjdGSGJiMnhtM09tQzhoWHVkRUlxRVU2a3gxZE5j
UT09PC9Nb2R1bHVzPjxFeHBvbmVudD5BUUFCPC9FeHBvbmVudD48L1JTQUtleVZhbHVlPlBLAwQU
AAAAAADAUy9c6CF7PzYAAAA2AAAAFgAAAHBheWxvYWQvb3Jkb25uYW5jZS50eHRPcmRvbm5hbmNl
IGRlIHRlc3QgdmVjdG9yaWVsbGUuIEF1Y3VuZSBkb25uZWUgcmVlbGxlLgpQSwECFAAUAAAAAADA
Uy9cy8FTYDMEAAAzBAAADQAAAAAAAAAAAAAAAAAAAAAAbWFuaWZlc3QuanNvblBLAQIUABQAAAAA
AMBTL1ygaZdhAAEAAAABAAANAAAAAAAAAAAAAAAAAF4EAABzaWduYXR1cmUuc2lnUEsBAhQAFAAA
AAAAwFMvXEx2YaqfAQAAnwEAAA4AAAAAAAAAAAAAAAAAiQUAAHNlbmRlci5kZW50a2V5UEsBAhQA
FAAAAAAAwFMvXOghez82AAAANgAAABYAAAAAAAAAAAAAAAAAVAcAAHBheWxvYWQvb3Jkb25uYW5j
ZS50eHRQSwUGAAAAAAQABAD2AAAAvgcAAAAA
-----END DENTPACK BASE64-----

## Empreinte du colis

86e3c701f65b6e8a98c2d6595d06a2fda1ac996c868b6b68ce3c389fa8d5f4fa (SHA-256, 2250 octets)
