import { defineEventHandler } from 'h3'
import { requestSession } from '../../utils/session'

export default defineEventHandler(event => requestSession(event, '/api/auth/login'))
