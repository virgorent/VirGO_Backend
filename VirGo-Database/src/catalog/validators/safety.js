import {
  date,
  enumOf,
  jsonSchema,
  string,
  uuid
} from '../helpers.js';

// Spec 113 de la API: denuncias y bloqueos entre usuarios (requisito de Google Play para contenido de usuarios).

export const REPORT_TARGET_TYPES = ['user', 'message', 'review', 'venue', 'provider'];
export const REPORT_REASONS = ['spam', 'inappropriate', 'harassment', 'fraud', 'other'];
export const REPORT_STATUSES = ['open', 'reviewed', 'dismissed'];

export const reportsValidator = jsonSchema('reports', {
  _id: uuid(),
  userId: uuid(),
  targetType: enumOf(REPORT_TARGET_TYPES),
  targetId: uuid(),
  reason: enumOf(REPORT_REASONS),
  details: string(500),
  status: enumOf(REPORT_STATUSES),
  createdAt: date()
}, ['_id', 'userId', 'targetType', 'targetId', 'reason', 'status', 'createdAt']);

export const blocksValidator = jsonSchema('blocks', {
  _id: uuid(),
  userId: uuid(),
  blockedUserId: uuid(),
  createdAt: date()
}, ['_id', 'userId', 'blockedUserId', 'createdAt']);
