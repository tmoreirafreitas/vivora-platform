// Base da API: mesma origem em produção; em dev o proxy (`proxy.conf.json`)
// encaminha `/api` para http://localhost:5000. Segredos jamais aqui — este
// arquivo vai para o bundle público.
export const environment = {
  apiUrl: '/api',
};
