exports.preTransform = function (model) {
  return model;
};

exports.postTransform = function (model) {
  var appTitle = (model._appTitle || model._appName || '').trim();
  var rawTitle = (model.title || '').trim();

  if (rawTitle) {
    if (appTitle && rawTitle !== appTitle) {
      model._pageTitle = rawTitle + ' | ' + appTitle;
    } else {
      model._pageTitle = rawTitle;
    }
    model._ogTitle = rawTitle;
  }

  var summaryText = '';
  if (typeof model.summary === 'string') {
    summaryText = model.summary.replace(/<[^>]*>/g, ' ').replace(/\s+/g, ' ').trim();
  }
  model._effectiveDescription = (model.description || summaryText || model._defaultDescription || '').trim();

  if (typeof model.sourceurl === 'string') {
    model.sourceurl = model.sourceurl.replace(/\/#L1$/, '').replace(/\/#L(\d+)$/, '#L$1');
  }
  if (typeof model.docurl === 'string') {
    model.docurl = model.docurl.replace(/\/#L1$/, '').replace(/\/#L(\d+)$/, '#L$1');
  }

  var baseUrl = (model._siteBaseUrl || '').replace(/\/+$/, '');
  var pagePath = (model._path || '').replace(/\\/g, '/').replace(/^\/+/, '');
  if (pagePath === 'index.html') {
    pagePath = '';
  } else if (pagePath.endsWith('/index.html')) {
    pagePath = pagePath.slice(0, -'index.html'.length);
  }
  if (baseUrl) {
    model._canonicalUrl = baseUrl + '/' + pagePath;
  }

  var socialImagePath = (model._socialImagePath || '').replace(/^\/+/, '');
  if (baseUrl && socialImagePath) {
    model._socialImageUrl = baseUrl + '/' + socialImagePath;
  }

  return model;
};
