import PropTypes from 'prop-types';
import React, { Component } from 'react';
import { Link } from 'react-router-dom';
import AuthorPoster from 'Author/AuthorPoster';
import Icon from 'Components/Icon';
import TextInput from 'Components/Form/TextInput';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import SpinnerButton from 'Components/Link/SpinnerButton';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import PageToolbar from 'Components/Page/Toolbar/PageToolbar';
import { icons } from 'Helpers/Props';
import createAjaxRequest from 'Utilities/createAjaxRequest';
import translate from 'Utilities/String/translate';
import styles from './SeriesIndex.css';

function getFirstCover(links) {
  if (!links || !links.length) {
    return [];
  }

  for (var i = 0; i < links.length; i++) {
    if (links[i].images && links[i].images.length) {
      return links[i].images;
    }
  }

  return [];
}

class SeriesIndex extends Component {

  constructor(props) {
    super(props);
    this.state = {
      expandedSeriesIds: [],
      searchTerm: '',
      searchResults: [],
      isSearching: false,
      addingSeriesIds: []
    };
    this._searchTimeout = null;
  }

  onToggleExpand = (seriesId) => {
    this.setState((state) => {
      const expanded = state.expandedSeriesIds;

      return {
        expandedSeriesIds: expanded.includes(seriesId)
          ? expanded.filter((id) => id !== seriesId)
          : [...expanded, seriesId]
      };
    });
  };

  onSearchChange = ({ value }) => {
    this.setState({ searchTerm: value });

    if (this._searchTimeout) {
      clearTimeout(this._searchTimeout);
    }

    if (!value.trim()) {
      this.setState({ searchResults: [], isSearching: false });
      return;
    }

    this.setState({ isSearching: true });

    this._searchTimeout = setTimeout(() => {
      const ajax = createAjaxRequest({
        url: '/api/v1/series/lookup',
        data: { term: value },
        dataType: 'json'
      });

      ajax.request.done((data) => {
        this.setState({ searchResults: data, isSearching: false });
      });

      ajax.request.fail(() => {
        this.setState({ searchResults: [], isSearching: false });
      });
    }, 400);
  };

  onAddSeriesPress = (hardcoverId) => {
    this.setState((state) => ({
      addingSeriesIds: [...state.addingSeriesIds, hardcoverId]
    }));

    const ajax = createAjaxRequest({
      url: `/api/v1/series/add/${hardcoverId}`,
      method: 'POST',
      dataType: 'json'
    });

    ajax.request.done(() => {
      this.setState((state) => ({
        addingSeriesIds: state.addingSeriesIds.filter((id) => id !== hardcoverId),
        searchTerm: '',
        searchResults: []
      }));

      this.props.fetchSeries();
    });

    ajax.request.fail(() => {
      this.setState((state) => ({
        addingSeriesIds: state.addingSeriesIds.filter((id) => id !== hardcoverId)
      }));
    });
  };

  render() {
    const {
      isFetching,
      isPopulated,
      items,
      error,
      searchingSeriesIds,
      onSearchSeriesPress
    } = this.props;

    const { expandedSeriesIds, searchTerm, searchResults, isSearching, addingSeriesIds } = this.state;

    return (
      <PageContent title={translate('Series')}>
        <PageToolbar />
        <PageContentBody>
          <div className={styles.searchContainer}>
            <div className={styles.searchIconContainer}>
              <Icon
                name={icons.SEARCH}
                size={18}
              />
            </div>

            <TextInput
              className={styles.searchInput}
              name="seriesSearch"
              value={searchTerm}
              placeholder="Search for a series to add..."
              onChange={this.onSearchChange}
            />
          </div>

          {
            isSearching &&
              <LoadingIndicator />
          }

          {
            !isSearching && searchResults.length > 0 &&
              <div className={styles.searchResults}>
                {
                  searchResults.map((result) => (
                    <div
                      key={result.id}
                      className={styles.searchResultItem}
                    >
                      {
                        result.imageUrl ?
                          <img
                            className={styles.searchResultImage}
                            src={result.imageUrl}
                            alt={result.title}
                          /> :
                          <div className={styles.searchResultNoImage}>
                            <Icon name={icons.BOOK} size={20} />
                          </div>
                      }

                      <div className={styles.searchResultInfo}>
                        <div className={styles.searchResultTitle}>
                          {result.title}
                        </div>

                        <div className={styles.searchResultMeta}>
                          {result.booksCount} books
                        </div>
                      </div>

                      <div className={styles.searchResultAction}>
                        {
                          result.inLibrary ?
                            <span className={styles.inLibrary}>In Library</span> :
                            <SpinnerButton
                              className={styles.addButton}
                              isSpinning={addingSeriesIds.includes(result.id)}
                              onPress={() => this.onAddSeriesPress(result.id)}
                            >
                              Add Series
                            </SpinnerButton>
                        }
                      </div>
                    </div>
                  ))
                }
              </div>
          }

          {
            isFetching && !isPopulated &&
              <LoadingIndicator />
          }

          {
            !isFetching && !!error &&
              <div>
                {translate('UnableToLoadSeries')}
              </div>
          }

          {
            isPopulated && !error && !items.length &&
              <div>
                {translate('NoSeriesFound')}
              </div>
          }

          {
            isPopulated && !error && !!items.length &&
              <div className={styles.grid}>
                {
                  items.map((item) => {
                    var images = getFirstCover(item.links);
                    var isSearching = searchingSeriesIds.includes(item.id);
                    var isExpanded = expandedSeriesIds.includes(item.id);
                    var sortedLinks = item.links
                      ? [...item.links].sort((a, b) => (a.position || '').localeCompare(b.position || '', undefined, { numeric: true }))
                      : [];

                    return (
                      <div
                        key={item.id}
                        className={styles.card}
                      >
                        <div className={styles.posterContainer}>
                          {
                            images.length > 0 ?
                              <AuthorPoster
                                className={styles.poster}
                                images={images}
                                coverType={'cover'}
                                size={250}
                                lazy={false}
                                overflow={true}
                              /> :
                              <div className={styles.noPoster}>
                                {item.title}
                              </div>
                          }
                        </div>

                        <div className={styles.info}>
                          <div className={styles.title}>
                            {item.title}
                          </div>
                          <div
                            className={styles.bookCount}
                            onClick={() => this.onToggleExpand(item.id)}
                          >
                            <span>{sortedLinks.length} in library</span>
                            <Icon
                              className={styles.expandIcon}
                              name={isExpanded ? icons.COLLAPSE : icons.EXPAND}
                              size={12}
                            />
                          </div>
                        </div>

                        {
                          isExpanded && sortedLinks.length > 0 &&
                            <div className={styles.bookList}>
                              {
                                sortedLinks.map((link) => (
                                  <Link
                                    key={link.id}
                                    className={styles.bookListItem}
                                    to={`/book/${link.bookId}`}
                                  >
                                    <span className={styles.bookPosition}>
                                      {link.position ? `#${link.position}` : '—'}
                                    </span>
                                    <span className={styles.bookListTitle}>
                                      {link.bookTitle || `Book ${link.bookId}`}
                                    </span>
                                    {
                                      link.monitored &&
                                        <Icon
                                          className={styles.monitoredIcon}
                                          name={icons.MONITORED}
                                          size={12}
                                        />
                                    }
                                  </Link>
                                ))
                              }
                            </div>
                        }

                        <div className={styles.actions}>
                          <SpinnerButton
                            className={styles.searchButton}
                            isSpinning={isSearching}
                            onPress={() => onSearchSeriesPress(item.id)}
                          >
                            Add & Search All Books
                          </SpinnerButton>
                        </div>
                      </div>
                    );
                  })
                }
              </div>
          }
        </PageContentBody>
      </PageContent>
    );
  }
}

SeriesIndex.propTypes = {
  isFetching: PropTypes.bool.isRequired,
  isPopulated: PropTypes.bool.isRequired,
  items: PropTypes.arrayOf(PropTypes.object).isRequired,
  error: PropTypes.object,
  searchingSeriesIds: PropTypes.arrayOf(PropTypes.number).isRequired,
  onSearchSeriesPress: PropTypes.func.isRequired,
  fetchSeries: PropTypes.func.isRequired
};

export default SeriesIndex;
