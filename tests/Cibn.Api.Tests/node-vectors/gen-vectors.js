// Generates the reference vectors in ../NodeVectors.cs using the ORIGINAL Node project's libraries and exact code
// paths (src/utils/password.utils.ts, token.utils.ts).
//
// You normally never need to run this: NodeVectors.cs is committed. Re-run it only if the wire contract changes.
//
//   NODE_PATH=/path/to/cibn-api-for-odoo/node_modules node gen-vectors.js > vectors.json
//
// then turn vectors.json into constants (one `public const string` per key, PascalCased) in NodeVectors.cs.
// Note bcrypt hashes are salted, so regenerating produces new (equally valid) hash strings.
const bcrypt = require('bcryptjs');
const jwt = require('jsonwebtoken');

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

console.log(JSON.stringify({
  bcryptPassword:'password123',bcryptHash:pw,
  longToken,longHash,longTokenTail,truncatedCompareInNode,
  JWT_SECRET,jwtValid:valid,jwtExpired:expired,jwtTampered:tampered},null,2));
