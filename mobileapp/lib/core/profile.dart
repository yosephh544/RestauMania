import 'dart:convert';
import 'package:cryptography/cryptography.dart';
import 'api.dart';
import 'models.dart';

// Only for servers that still run ResponseEncryption:LegacyEncryptedProfile. Pass it
// with --dart-define; never put a key in source, since anything shipped in the app
// can be read out of it.
const responseEncryptionKey = String.fromEnvironment('RESPONSE_ENCRYPTION_KEY');

/// Reads /auth/me. Current servers return the profile as plain JSON; legacy servers
/// pack each field as base64(nonce + ciphertext + GCM tag).
Future<Staff> decodeStaffProfile(Json response, {String username = ''}) async {
  if (response['permissions'] is List) {
    return Staff.fromJson({
      'id': '${response['id']}', 'fullName': '${response['fullName']}',
      'role': '${response['role']}',
      'permissions': (response['permissions'] as List).whereType<String>().toList(),
      'username': username,
      // /auth/me succeeds only for an active staff account.
      'isActive': true,
    });
  }
  if (responseEncryptionKey.trim().isEmpty) {
    throw const ApiException(
        'The app needs the restaurant profile key. Contact your administrator.');
  }
  try {
    final digest =
        await Sha256().hash(utf8.encode(responseEncryptionKey.trim()));
    final key = SecretKey(digest.bytes);
    Future<String> decrypt(dynamic value) async {
      final payload = base64Decode(value as String);
      if (payload.length < 28) throw const FormatException('Invalid profile');
      final clear = await AesGcm.with256bits().decrypt(
          SecretBox(payload.sublist(12, payload.length - 16),
              nonce: payload.sublist(0, 12),
              mac: Mac(payload.sublist(payload.length - 16))),
          secretKey: key);
      return utf8.decode(clear);
    }

    final fields = await Future.wait([
      decrypt(response['id']),
      decrypt(response['fullName']),
      decrypt(response['role']),
      decrypt(response['permissions'])
    ]);
    return Staff.fromJson({
      'id': fields[0], 'fullName': fields[1], 'role': fields[2],
      'permissions': jsonDecode(fields[3]), 'username': username,
      // /auth/me succeeds only for an active staff account.
      'isActive': true,
    });
  } catch (_) {
    throw const ApiException(
        'Could not read your staff profile. Check that the app profile key matches the restaurant server.');
  }
}
