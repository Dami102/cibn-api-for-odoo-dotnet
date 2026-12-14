// Generates the reference vectors in ../NodeVectors.cs using the ORIGINAL Node project's libraries and exact code
// paths (src/utils/keys.utils.ts, password.utils.ts, token.utils.ts).
//
// You normally never need to run this: NodeVectors.cs is committed. Re-run it only if the wire contract changes.
//
//   NODE_PATH=/path/to/cibn-api-for-odoo/node_modules node gen-vectors.js > vectors.json
//
// then turn vectors.json into constants (one `public const string` per key, PascalCased) in NodeVectors.cs.
// Note bcrypt hashes are salted, so regenerating produces new (equally valid) hash strings.
const crypto = require('crypto');
const bcrypt = require('bcryptjs');
const jwt = require('jsonwebtoken');

const AES_SECRET = 'AbCdEfGhIjKlMnOp', AES_IV = '0123456789abcdef';

// --- keys.utils.ts encryptData
function encrypt(data) {
  const c = crypto.createCipheriv('aes-128-cbc', Buffer.from(AES_SECRET,'utf-8'), Buffer.from(AES_IV,'utf-8'));
  let e = c.update(data,'utf-8','hex'); e += c.final('hex'); return e;
}
const plain1 = JSON.stringify({Message:'Success',Amount:3000,HasError:false,Params:{'Membership No':'102637'},ErrorMessages:[]});
const plain2 = JSON.stringify({Message:'Zoë <ok> & +234 Ọlá',HasError:false,Amount:null});
// --- generateSignature, with the date pinned to 2025-11-17
const date = new Date('2025-11-17T23:59:59Z');
const yyyymmdd = date.toISOString().slice(0,10).replace(/-/g,'');
const signature = crypto.createHash('sha256').update(yyyymmdd + AES_SECRET).digest('hex');
// --- generateHmacSignature
const hmacData = encrypt(plain1);
const hmac = crypto.createHmac('sha256', AES_SECRET).update(hmacData).digest('hex');

// --- bcryptjs
const pw = bcrypt.hashSync('password123', 10);
const longToken = 'eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJpZCI6NDIsImVtYWlsIjoiYUBiLmMiLCJ0aXRsZSI6Ik1yIiwiaWF0IjoxNzAwMDAwMDAwLCJleHAiOjQxMDI0NDQ4MDB9.signaturePartOne';
const longHash = bcrypt.hashSync(longToken, 10);
const longTokenTail = longToken.slice(0, 80) + 'DIFFERENT-TAIL-AFTER-72-BYTES';
const truncatedCompareInNode = bcrypt.compareSync(longTokenTail, longHash);

// --- jsonwebtoken (HS256), fixed iat/exp so the vectors are deterministic
const JWT_SECRET = 'a-test-secret-that-is-long-enough-123';
const valid = jwt.sign({id:42,email:'a@b.c',title:'Mr',iat:1700000000,exp:4102444800}, JWT_SECRET);
const expired = jwt.sign({id:42,email:'a@b.c',title:'Mr',iat:1700000000,exp:1700003600}, JWT_SECRET);
const tampered = valid.slice(0,-3) + (valid.endsWith('AAA') ? 'BBB' : 'AAA');

console.log(JSON.stringify({AES_SECRET,AES_IV,plain1,cipher1:encrypt(plain1),plain2,cipher2:encrypt(plain2),
  signatureDate:'2025-11-17T23:59:59Z',signature,hmacData,hmac,
  bcryptPassword:'password123',bcryptHash:pw,
  longToken,longHash,longTokenTail,truncatedCompareInNode,
  JWT_SECRET,jwtValid:valid,jwtExpired:expired,jwtTampered:tampered},null,2));
